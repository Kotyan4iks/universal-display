package org.universaldisplay.client;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.security.KeyStore;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.Base64;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import javax.net.ssl.KeyManagerFactory;
import javax.net.ssl.SSLContext;
import javax.net.ssl.SSLException;
import javax.net.ssl.SSLServerSocket;
import javax.net.ssl.SSLSocket;

public final class TransportTests {
    private static final String PIN = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";
    private static final String INVITE = "ICEiIyQlJicoKSorLC0uLzAxMjM0NTY3ODk6Ozw9Pj8";
    private static final byte[] ACCEPTED = {2, 0, 0, 0, 2, '{', '}'};

    public static void main(String[] args) throws Exception {
        parsesAndValidatesInvitations();
        requiresAnIndependentCredential();
        preservesExactFrameBytes();
        rejectsInvalidTypesLengthsAndDirections();
        enforcesHandshakeBeforeMedia();
        exchangesFramesOverPinnedTls(args[0]);
        rejectsUnpinnedAndExpiredCertificatesBeforeHello(args[0], args[1]);
        System.out.println("Passed 7 Android transport checks (including real loopback TLS).");
    }

    private static void parsesAndValidatesInvitations() throws Exception {
        ConnectionTarget target = ConnectionTarget.fromInvitation("  ud1:192.168.10.3:43820:" + PIN + ":" + INVITE + "\n");
        require(target.pairing && target.port == 43820 && target.secret.equals(INVITE), "invitation fields");
        require(target.address.getHostAddress().equals("192.168.10.3"), "numeric IPv4 address");
        byte[] expected = new byte[32];
        for (int i = 0; i < expected.length; i++) {
            expected[i] = (byte) i;
        }
        require(Arrays.equals(expected, target.pinBytes()), "32-byte SHA-256 pin decoding");
        for (String endpoint : new String[]{"127.1:42", "127.0.0.01:42", "256.0.0.1:42", "localhost:42", "127.0.0.1:0", "127.0.0.1:+42", "127.0.0.1:65536"}) {
            rejects(IllegalArgumentException.class,
                () -> ConnectionTarget.fromInvitation("ud1:" + endpoint + ":" + PIN + ":" + INVITE));
        }
        rejects(IllegalArgumentException.class,
            () -> ConnectionTarget.fromInvitation("ud1:127.0.0.1:42:" + PIN + "=:" + INVITE));
        rejects(IllegalArgumentException.class,
            () -> ConnectionTarget.fromInvitation("ud1:127.0.0.1:42:" + PIN.replace('8', '9') + ":" + INVITE));
        rejects(IllegalArgumentException.class,
            () -> ConnectionTarget.fromInvitation("ud2:127.0.0.1:42:" + PIN + ":" + INVITE));
    }

    private static void requiresAnIndependentCredential() throws Exception {
        ConnectionTarget pairing = ConnectionTarget.fromInvitation("ud1:127.0.0.1:42:" + PIN + ":" + INVITE);
        rejects(IllegalArgumentException.class, () -> pairing.withCredential(INVITE));
        rejects(IllegalArgumentException.class, () -> pairing.withCredential(PIN));
        rejects(IllegalArgumentException.class, () -> pairing.withCredential("invalid"));
        String credential = "QEFCQ0RFRkdISUpLTE1OT1BRUlNUVVZXWFlaW1xdXl8";
        ConnectionTarget trusted = pairing.withCredential(credential);
        require(!trusted.pairing && trusted.secret.equals(credential), "new resume credential");
        require(trusted.pin.equals(PIN) && trusted.port == 42 && trusted.address.equals(pairing.address), "trusted host unchanged");
    }

    private static void preservesExactFrameBytes() throws Exception {
        byte[] ping = {'p', 'i', 'n', 'g', 1, 0, -1, 2};
        WireProtocol.ServerFrames frames = reader(true, ACCEPTED, fixture(6, ping), fixture(5, new byte[0]));
        require(frames.read().type == 2, "accepted type");
        require(Arrays.equals(frames.read().payload, ping), "opaque ping payload");
        require(frames.read().type == 5, "clear type");
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        WireProtocol.writeClient(new DataOutputStream(bytes), 7, ping);
        require(Arrays.equals(bytes.toByteArray(), new byte[]{7, 0, 0, 0, 8, 'p', 'i', 'n', 'g', 1, 0, -1, 2}), "exact pong header and payload");
        WireProtocol.ServerFrames truncated = reader(true, ACCEPTED, new byte[]{6, 0, 0, 0, 8, 1});
        truncated.read();
        rejects(EOFException.class, truncated::read);
    }

    private static void rejectsInvalidTypesLengthsAndDirections() throws Exception {
        for (byte[] header : new byte[][]{
            {4, 0, -128, 0, 1}, {4, -1, -1, -1, -1}, {1, 0, 0, 0, 0},
            {5, 0, 0, 0, 1}, {6, 0, 0, 0, 7}, {10, 0, 0, 0, 3}, {10, 0, 0, 75, 4},
            {7, 0, 0, 0, 8}, {11, 0, 0, 0, 1}, {-1, 0, 0, 0, 0}, {4, 0, 0, 0, 0}
        }) {
            WireProtocol.ServerFrames frames = reader(true, ACCEPTED, header);
            frames.read();
            rejects(WireProtocol.InvalidFrame.class, frames::read);
        }
        rejects(WireProtocol.InvalidFrame.class, () -> reader(true, new byte[]{2, 0, 1, 0, 1}).read());
        rejects(WireProtocol.InvalidFrame.class, () -> reader(true, new byte[]{8, 0, 0, 0, 0}).read());
        WireProtocol.ServerFrames pcm = reader(true, ACCEPTED, fixture(10, new byte[19_200]), fixture(11, new byte[0]));
        pcm.read();
        require(pcm.read().payload.length == 19_200 && pcm.read().type == 11, "maximum PCM and audio reset");
    }

    private static void enforcesHandshakeBeforeMedia() throws Exception {
        byte[] pairing = {3, 0, 0, 0, 0};
        rejects(WireProtocol.InvalidFrame.class, () -> reader(true, fixture(4, new byte[]{1})).read());
        rejects(WireProtocol.InvalidFrame.class, () -> reader(false, pairing).read());
        WireProtocol.ServerFrames accepted = reader(true, pairing, ACCEPTED, ACCEPTED);
        require(accepted.read().type == 3 && accepted.read().type == 2, "pending approval then acceptance");
        rejects(WireProtocol.InvalidFrame.class, accepted::read);
        WireProtocol.ServerFrames denied = reader(true, fixture(8, "{\"reason\":\"denied\"}".getBytes(StandardCharsets.UTF_8)), ACCEPTED);
        require(denied.read().type == 8, "rejection arrives before acceptance");
        rejects(WireProtocol.InvalidFrame.class, denied::read);
    }

    private static void exchangesFramesOverPinnedTls(String fixture) throws Exception {
        runTlsFixture(fixture, false, true);
    }

    private static void rejectsUnpinnedAndExpiredCertificatesBeforeHello(String valid, String expired) throws Exception {
        runTlsFixture(valid, true, false);
        runTlsFixture(expired, false, false);
    }

    private static void runTlsFixture(String fixture, boolean wrongPin, boolean expectHandshake) throws Exception {
        char[] password = "androidtest".toCharArray();
        KeyStore keys = KeyStore.getInstance("PKCS12");
        try (InputStream input = Files.newInputStream(Paths.get(fixture))) {
            keys.load(input, password);
        }
        byte[] pin = MessageDigest.getInstance("SHA-256").digest(keys.getCertificate("transport-test").getEncoded());
        if (wrongPin) {
            pin[0] ^= 1;
        }
        KeyManagerFactory managers = KeyManagerFactory.getInstance(KeyManagerFactory.getDefaultAlgorithm());
        managers.init(keys, password);
        SSLContext context = SSLContext.getInstance("TLS");
        context.init(managers.getKeyManagers(), null, null);
        InetAddress loopback = InetAddress.getByAddress(new byte[]{127, 0, 0, 1});
        ExecutorService worker = Executors.newSingleThreadExecutor();
        byte[] hello = "{\"version\":1}".getBytes(StandardCharsets.UTF_8);
        try (SSLServerSocket server = (SSLServerSocket) context.getServerSocketFactory().createServerSocket(0, 1, loopback)) {
            server.setEnabledProtocols(new String[]{"TLSv1.2"});
            server.setSoTimeout(5_000);
            Future<Boolean> receivedHello = worker.submit(() -> {
                try (SSLSocket peer = (SSLSocket) server.accept()) {
                    peer.setSoTimeout(5_000);
                    try {
                        peer.startHandshake();
                    } catch (IOException rejection) {
                        if (expectHandshake) {
                            throw rejection;
                        }
                        return false;
                    }
                    DataInputStream input = new DataInputStream(peer.getInputStream());
                    require(input.readUnsignedByte() == 1 && input.readInt() == 13, "host received Hello frame header");
                    byte[] received = new byte[13];
                    input.readFully(received);
                    require(Arrays.equals(received, hello), "host received Hello bytes");
                    peer.getOutputStream().write(ACCEPTED);
                    peer.getOutputStream().flush();
                    return true;
                }
            });
            String wirePin = Base64.getUrlEncoder().withoutPadding().encodeToString(pin);
            ConnectionTarget target = ConnectionTarget.fromInvitation("ud1:127.0.0.1:" + server.getLocalPort() + ":" + wirePin + ":" + INVITE);
            try (Socket connection = new Socket()) {
                connection.connect(new InetSocketAddress(target.address, target.port), 5_000);
                try (SSLSocket tls = PinnedTls.wrap(connection, target)) {
                    tls.setSoTimeout(5_000);
                    if (expectHandshake) {
                        tls.startHandshake();
                        WireProtocol.writeClient(new DataOutputStream(tls.getOutputStream()), 1, hello);
                        require(new WireProtocol.ServerFrames(new DataInputStream(tls.getInputStream()), true).read().type == 2, "accepted over TLS");
                    } else {
                        rejects(SSLException.class, tls::startHandshake);
                    }
                }
            }
            require(receivedHello.get(6, TimeUnit.SECONDS) == expectHandshake, "credentials sent only to the pinned, current certificate");
        } finally {
            worker.shutdownNow();
        }
    }

    private static byte[] fixture(int type, byte[] payload) throws IOException {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        DataOutputStream output = new DataOutputStream(bytes);
        output.writeByte(type);
        output.writeInt(payload.length);
        output.write(payload);
        return bytes.toByteArray();
    }

    private static WireProtocol.ServerFrames reader(boolean pairing, byte[]... frames) throws IOException {
        ByteArrayOutputStream joined = new ByteArrayOutputStream();
        for (byte[] frame : frames) {
            joined.write(frame);
        }
        return new WireProtocol.ServerFrames(new DataInputStream(new ByteArrayInputStream(joined.toByteArray())), pairing);
    }

    private static void require(boolean condition, String detail) {
        if (!condition) {
            throw new AssertionError(detail);
        }
    }

    private static void rejects(Class<? extends Exception> expected, CheckedAction action) throws Exception {
        try {
            action.run();
        } catch (Exception caught) {
            if (expected.isInstance(caught)) {
                return;
            }
            throw caught;
        }
        throw new AssertionError("Expected " + expected.getSimpleName());
    }

    private interface CheckedAction {
        void run() throws Exception;
    }
}
