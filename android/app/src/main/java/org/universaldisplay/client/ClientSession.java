package org.universaldisplay.client;

import android.graphics.Bitmap;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.ByteBuffer;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.ScheduledFuture;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicReference;
import javax.net.ssl.SSLHandshakeException;
import javax.net.ssl.SSLSocket;
import org.json.JSONException;
import org.json.JSONObject;
import org.json.JSONTokener;

final class ClientSession implements Runnable, AutoCloseable {
    enum Stage { CONNECTING, PAIRING, CONNECTED, RECONNECTING, STOPPED }

    interface Listener {
        void onState(ClientSession session, Stage stage, int message, String transport);
        void onFrame(ClientSession session, Bitmap frame);
    }

    private static final int CONNECT_MS = 5_000;
    private static final int TLS_MS = 8_000;
    private static final int WRITE_MS = 5_000;
    private static final int APPROVAL_MS = 120_000;
    private static final int IDLE_MS = 16_000;

    private final Object lifecycle = new Object();
    private final AtomicReference<ConnectionTarget> selected;
    private final ClientPreferences preferences;
    private final DeviceCapabilities capabilities;
    private final ScheduledExecutorService deadlines;
    private final Listener listener;
    private final PcmPlayer audio = new PcmPlayer();
    private volatile boolean closed;
    private Socket currentSocket;
    private boolean acceptedThisAttempt;

    ClientSession(AtomicReference<ConnectionTarget> selected, ClientPreferences preferences,
            DeviceCapabilities capabilities, ScheduledExecutorService deadlines, Listener listener) {
        this.selected = selected;
        this.preferences = preferences;
        this.capabilities = capabilities;
        this.deadlines = deadlines;
        this.listener = listener;
    }

    @Override
    public void run() {
        long retryDelay = 1_000;
        notifyState(Stage.CONNECTING, R.string.connecting, null);
        try {
            while (!closed) {
                acceptedThisAttempt = false;
                try {
                    connect(selected.get());
                    return;
                } catch (StopSession terminal) {
                    stopWithMessage(terminal.message);
                    return;
                } catch (SSLHandshakeException | GeneralSecurityException trustError) {
                    stopWithMessage(R.string.tls_rejected);
                    return;
                } catch (WireProtocol.InvalidFrame | JSONException invalid) {
                    stopWithMessage(R.string.invalid_host_data);
                    return;
                } catch (IOException linkError) {
                    clearOutput();
                    if (closed) {
                        return;
                    }
                    if (selected.get().pairing) {
                        notifyState(Stage.STOPPED, R.string.invite_connection_lost, null);
                        return;
                    }
                    if (acceptedThisAttempt) {
                        retryDelay = 1_000;
                    }
                    notifyState(Stage.RECONNECTING, R.string.reconnecting, null);
                    if (!waitToReconnect(retryDelay)) {
                        return;
                    }
                    retryDelay = Math.min(10_000, retryDelay * 2);
                }
            }
        } finally {
            audio.close();
        }
    }

    private void connect(ConnectionTarget target) throws IOException, GeneralSecurityException, JSONException, StopSession {
        Socket raw = new Socket();
        SSLSocket tls = null;
        try {
            synchronized (lifecycle) {
                if (closed) {
                    return;
                }
                currentSocket = raw;
            }
            raw.connect(new InetSocketAddress(target.address, target.port), CONNECT_MS);
            raw.setTcpNoDelay(true);
            tls = PinnedTls.wrap(raw, target);
            tls.setSoTimeout(TLS_MS);
            ScheduledFuture<?> handshakeDeadline = closeAfter(raw, TLS_MS);
            try {
                tls.startHandshake();
            } finally {
                handshakeDeadline.cancel(false);
            }

            DataOutputStream output = new DataOutputStream(tls.getOutputStream());
            WireProtocol.ServerFrames input = new WireProtocol.ServerFrames(new DataInputStream(tls.getInputStream()), target.pairing);
            JSONObject hello = new JSONObject()
                .put("version", WireProtocol.VERSION)
                .put("deviceId", preferences.deviceId)
                .put(target.pairing ? "invite" : "credential", target.secret)
                .put("capabilities", capabilities.snapshot());
            send(raw, output, WireProtocol.HELLO, jsonBytes(hello));

            int approvalTimeout = target.pairing ? APPROVAL_MS : IDLE_MS;
            tls.setSoTimeout(approvalTimeout);
            ScheduledFuture<?> approvalDeadline = closeAfter(raw, approvalTimeout);
            try {
                waitForAcceptance(target, input);
            } finally {
                approvalDeadline.cancel(false);
            }
            tls.setSoTimeout(IDLE_MS);
            receive(raw, output, input);
        } finally {
            closeQuietly(raw);
            closeQuietly(tls);
            synchronized (lifecycle) {
                currentSocket = null;
            }
        }
    }

    private void waitForAcceptance(ConnectionTarget target, WireProtocol.ServerFrames input)
            throws IOException, JSONException, StopSession {
        WireProtocol.Frame reply = input.read();
        if (reply.type == WireProtocol.PAIRING_REQUIRED) {
            notifyState(Stage.PAIRING, R.string.approve_on_pc, null);
            reply = input.read();
        }
        JSONObject message = parseJson(reply.payload);
        if (reply.type == WireProtocol.REJECTED) {
            reject(target, message);
        }
        String transport = message.optString("transport", "");
        if (!Integer.valueOf(WireProtocol.VERSION).equals(message.opt("version"))
                || !(transport.equals("USB") || transport.equals("Wi-Fi"))) {
            throw new WireProtocol.InvalidFrame("Invalid acceptance message");
        }
        boolean saved = true;
        if (target.pairing) {
            ConnectionTarget trusted;
            try {
                trusted = target.withCredential(message.getString("credential"));
            } catch (IllegalArgumentException invalid) {
                throw new WireProtocol.InvalidFrame("Invalid issued credential");
            }
            saved = preferences.saveTrusted(trusted);
            selected.set(trusted);
        } else if (message.has("credential")) {
            throw new WireProtocol.InvalidFrame("Unexpected replacement credential");
        }
        acceptedThisAttempt = true;
        notifyState(Stage.CONNECTED, saved ? R.string.waiting : R.string.waiting_unsaved, transport);
    }

    private void reject(ConnectionTarget target, JSONObject message) throws StopSession, IOException {
        switch (message.optString("reason", "")) {
            case "denied": throw new StopSession(R.string.pairing_declined);
            case "untrusted":
                if (!target.pairing) {
                    preferences.forgetRevoked(target);
                }
                throw new StopSession(R.string.untrusted);
            case "version": throw new StopSession(R.string.incompatible_host);
            case "busy":
                if (!target.pairing) {
                    throw new IOException("Host is busy");
                }
                throw new StopSession(R.string.host_busy);
            default: throw new StopSession(R.string.pairing_invalid);
        }
    }

    private void receive(Socket raw, DataOutputStream output, WireProtocol.ServerFrames input) throws IOException, JSONException {
        long sentRevision = capabilities.revision();
        send(raw, output, WireProtocol.CAPABILITIES, jsonBytes(capabilities.snapshot()));
        while (!closed) {
            WireProtocol.Frame frame = input.read();
            switch (frame.type) {
                case WireProtocol.IMAGE:
                    listener.onFrame(this, DisplayFrame.decode(frame.payload));
                    break;
                case WireProtocol.CLEAR:
                    clearOutput();
                    break;
                case WireProtocol.PING:
                    send(raw, output, WireProtocol.PONG, frame.payload);
                    break;
                case WireProtocol.AUDIO:
                    audio.submit(frame.payload);
                    break;
                case WireProtocol.AUDIO_RESET:
                    audio.reset();
                    break;
                default:
                    throw new WireProtocol.InvalidFrame("Unexpected media frame");
            }
            long revision = capabilities.revision();
            if (sentRevision != revision) {
                send(raw, output, WireProtocol.CAPABILITIES, jsonBytes(capabilities.snapshot()));
                sentRevision = revision;
            }
        }
    }

    private void send(Socket raw, DataOutputStream output, int type, byte[] payload) throws IOException {
        if (closed) {
            throw new IOException("Connection cancelled");
        }
        ScheduledFuture<?> timeout = closeAfter(raw, WRITE_MS);
        try {
            WireProtocol.writeClient(output, type, payload);
        } finally {
            timeout.cancel(false);
        }
    }

    private ScheduledFuture<?> closeAfter(Socket raw, int millis) throws IOException {
        try {
            return deadlines.schedule(() -> closeQuietly(raw), millis, TimeUnit.MILLISECONDS);
        } catch (RejectedExecutionException stopped) {
            throw new IOException("Connection cancelled", stopped);
        }
    }

    private boolean waitToReconnect(long millis) {
        synchronized (lifecycle) {
            if (!closed) {
                try {
                    lifecycle.wait(millis);
                } catch (InterruptedException stopped) {
                    Thread.currentThread().interrupt();
                    return false;
                }
            }
            return !closed;
        }
    }

    private void stopWithMessage(int message) {
        clearOutput();
        notifyState(Stage.STOPPED, message, null);
    }

    private void clearOutput() {
        audio.reset();
        listener.onFrame(this, null);
    }

    private void notifyState(Stage stage, int message, String transport) {
        if (!closed) {
            listener.onState(this, stage, message, transport);
        }
    }

    @Override
    public void close() {
        Socket raw;
        synchronized (lifecycle) {
            closed = true;
            raw = currentSocket;
            lifecycle.notifyAll();
        }
        audio.close();
        closeQuietly(raw);
    }

    private static JSONObject parseJson(byte[] bytes) throws WireProtocol.InvalidFrame, JSONException {
        String decoded;
        try {
            decoded = StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(bytes)).toString();
        } catch (CharacterCodingException invalid) {
            throw new WireProtocol.InvalidFrame("Invalid JSON encoding");
        }
        JSONTokener tokens = new JSONTokener(decoded);
        Object value = tokens.nextValue();
        if (!(value instanceof JSONObject) || tokens.nextClean() != 0) {
            throw new WireProtocol.InvalidFrame("Expected a JSON object");
        }
        return (JSONObject) value;
    }

    private static byte[] jsonBytes(JSONObject object) {
        return object.toString().getBytes(StandardCharsets.UTF_8);
    }

    private static void closeQuietly(Socket socket) {
        if (socket != null) {
            try {
                socket.close();
            } catch (IOException alreadyClosed) {
                // The socket has finished or will be reclaimed by its owner.
            }
        }
    }

    private static final class StopSession extends Exception {
        final int message;

        StopSession(int message) {
            this.message = message;
        }
    }
}
