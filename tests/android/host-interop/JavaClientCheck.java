package org.universaldisplay.client;

import java.io.BufferedReader;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.EOFException;
import java.io.IOException;
import java.io.InputStreamReader;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.net.SocketException;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Base64;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import javax.net.ssl.SSLException;
import javax.net.ssl.SSLSocket;

public final class JavaClientCheck {
    private static final String DEVICE_ID = "d3099300-110e-4ab8-8ded-bf599bf513c4";
    private static final byte[] IMAGE = Base64.getDecoder().decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRioAAAAASUVORK5CYII=");
    private static final Pattern CREDENTIAL = Pattern.compile("\"credential\":\"([A-Za-z0-9_-]{43})\"");

    public static void main(String[] args) throws Exception {
        BufferedReader commands = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        ConnectionTarget pairing = ConnectionTarget.fromInvitation(commands.readLine());
        ConnectionTarget trusted;
        try (Peer initial = new Peer(pairing)) {
            initial.expect(WireProtocol.PAIRING_REQUIRED);
            String accepted = new String(initial.expect(WireProtocol.ACCEPTED), StandardCharsets.UTF_8);
            require(accepted.contains("\"transport\":\"USB\""), "Unexpected accepted transport");
            Matcher parsed = CREDENTIAL.matcher(accepted);
            require(parsed.find(), "No independent credential arrived");
            trusted = pairing.withCredential(parsed.group(1));
            initial.send(WireProtocol.CAPABILITIES, capabilities(720, 1280, "portrait"));
            System.out.println("paired");
            boolean gotPongablePing = false;
            boolean gotImage = false;
            while (!gotPongablePing || !gotImage) {
                WireProtocol.Frame frame = initial.frames.read();
                if (frame.type == WireProtocol.PING) {
                    initial.pong(frame.payload);
                    gotPongablePing = true;
                } else {
                    require(frame.type == WireProtocol.IMAGE && Arrays.equals(frame.payload, IMAGE), "Wrong PNG frame");
                    gotImage = true;
                }
            }
            System.out.println("image-and-heartbeat");
            require(Arrays.equals(initial.expect(WireProtocol.AUDIO), new byte[]{2, 0, 3, 0}), "Wrong authorized PCM");
            System.out.println("pcm");
            initial.expect(WireProtocol.AUDIO_RESET);
            System.out.println("audio-reset");
            initial.expect(WireProtocol.CLEAR);
            System.out.println("clear");
        }
        require("resume".equals(commands.readLine()), "Missing resume step");
        try (Peer resumed = new Peer(trusted)) {
            String accepted = new String(resumed.expect(WireProtocol.ACCEPTED), StandardCharsets.UTF_8);
            require(!CREDENTIAL.matcher(accepted).find(), "Resume carried a credential");
            require(Arrays.equals(resumed.expect(WireProtocol.IMAGE), IMAGE), "Persistent image was not replayed");
            System.out.println("resumed-and-replayed");
            try {
                resumed.frames.read();
                throw new AssertionError("Expected the revoked peer to disconnect");
            } catch (EOFException | SocketException | SSLException expected) {
                // Revocation closes the live socket.
            }
        }
        try (Peer revoked = new Peer(trusted)) {
            String denied = new String(revoked.expect(WireProtocol.REJECTED), StandardCharsets.UTF_8);
            require(denied.contains("\"reason\":\"untrusted\""), "Revoked credential was not rejected");
            System.out.println("revoked");
        }
    }

    private static String capabilities(int width, int height, String orientation) {
        return "{\"manufacturer\":\"Fixture\",\"model\":\"Interoperability\",\"name\":\"Local Java fixture\","
            + "\"androidVersion\":\"7.0\",\"apiLevel\":24,\"clientVersion\":\"0.1.0\",\"abis\":[\"armeabi-v7a\"],"
            + "\"width\":" + width + ",\"height\":" + height + ",\"orientation\":\"" + orientation + "\","
            + "\"densityDpi\":320,\"refreshHz\":60,\"batteryPercent\":null}";
    }

    private static void require(boolean actual, String failure) {
        if (!actual) throw new AssertionError(failure);
    }

    private static final class Peer implements AutoCloseable {
        private final Socket raw;
        private final SSLSocket tls;
        final WireProtocol.ServerFrames frames;
        private final DataOutputStream output;

        Peer(ConnectionTarget target) throws Exception {
            raw = new Socket();
            raw.connect(new InetSocketAddress(target.address, target.port), 5000);
            tls = PinnedTls.wrap(raw, target);
            tls.setSoTimeout(9000);
            tls.startHandshake();
            output = new DataOutputStream(tls.getOutputStream());
            frames = new WireProtocol.ServerFrames(new DataInputStream(tls.getInputStream()), target.pairing);
            send(WireProtocol.HELLO, "{\"version\":1,\"deviceId\":\"" + DEVICE_ID + "\",\""
                + (target.pairing ? "invite" : "credential") + "\":\"" + target.secret + "\",\"capabilities\":"
                + capabilities(1280, 720, "landscape") + "}");
        }

        void send(int type, String payload) throws IOException {
            WireProtocol.writeClient(output, type, payload.getBytes(StandardCharsets.UTF_8));
        }

        void pong(byte[] payload) throws IOException {
            WireProtocol.writeClient(output, WireProtocol.PONG, payload);
        }

        byte[] expect(int type) throws IOException {
            WireProtocol.Frame frame = frames.read();
            while (frame.type == WireProtocol.PING && type != WireProtocol.PING) {
                pong(frame.payload);
                frame = frames.read();
            }
            require(frame.type == type, "Unexpected host frame " + frame.type + " for " + type);
            return frame.payload;
        }

        @Override public void close() throws IOException {
            raw.close();
            tls.close();
        }
    }
}
