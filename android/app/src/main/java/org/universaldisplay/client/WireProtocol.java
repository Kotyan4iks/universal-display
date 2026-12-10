package org.universaldisplay.client;

import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;

final class WireProtocol {
    static final int VERSION = 1;
    static final int HELLO = 1;
    static final int ACCEPTED = 2;
    static final int PAIRING_REQUIRED = 3;
    static final int IMAGE = 4;
    static final int CLEAR = 5;
    static final int PING = 6;
    static final int PONG = 7;
    static final int REJECTED = 8;
    static final int CAPABILITIES = 9;
    static final int AUDIO = 10;
    static final int AUDIO_RESET = 11;

    private static final int MAX_JSON_BYTES = 65_536;
    private static final int MAX_IMAGE_BYTES = 8_388_608;
    private static final int MAX_AUDIO_BYTES = 19_200;

    private WireProtocol() { }

    static void writeClient(DataOutputStream output, int type, byte[] payload) throws IOException {
        boolean valid = type == PONG && payload.length == 8;
        if (type == HELLO || type == CAPABILITIES) {
            valid = isNonEmptyWithin(payload.length, MAX_JSON_BYTES);
        }
        if (!valid) {
            throw new InvalidFrame("Invalid client frame");
        }
        output.writeByte(type);
        output.writeInt(payload.length);
        output.write(payload);
        output.flush();
    }

    private static boolean isNonEmptyWithin(int length, int maximum) {
        return length > 0 && length <= maximum;
    }

    static final class ServerFrames {
        private final DataInputStream input;
        private final boolean pairing;
        private boolean awaitingApproval;
        private boolean accepted;
        private boolean rejected;

        ServerFrames(DataInputStream input, boolean pairing) {
            this.input = input;
            this.pairing = pairing;
        }

        Frame read() throws IOException {
            int type = input.readUnsignedByte();
            int length = input.readInt();
            if (!validLength(type, length) || !validState(type)) {
                throw new InvalidFrame("Invalid host frame");
            }
            byte[] payload = new byte[length];
            input.readFully(payload);
            accepted |= type == ACCEPTED;
            awaitingApproval |= type == PAIRING_REQUIRED;
            rejected |= type == REJECTED;
            return new Frame(type, payload);
        }

        private boolean validState(int type) {
            if (rejected) {
                return false;
            }
            if (accepted) {
                return type != ACCEPTED && type != REJECTED && type != PAIRING_REQUIRED;
            }
            return type == ACCEPTED || type == REJECTED || (pairing && !awaitingApproval && type == PAIRING_REQUIRED);
        }

        private static boolean validLength(int type, int length) {
            switch (type) {
                case ACCEPTED:
                case REJECTED:
                    return isNonEmptyWithin(length, MAX_JSON_BYTES);
                case PAIRING_REQUIRED:
                case CLEAR:
                case AUDIO_RESET:
                    return length == 0;
                case IMAGE:
                    return isNonEmptyWithin(length, MAX_IMAGE_BYTES);
                case PING:
                    return length == 8;
                case AUDIO:
                    return isNonEmptyWithin(length, MAX_AUDIO_BYTES) && length % 4 == 0;
                default:
                    return false;
            }
        }
    }

    static final class Frame {
        final int type;
        final byte[] payload;

        Frame(int type, byte[] payload) {
            this.type = type;
            this.payload = payload;
        }
    }

    static final class InvalidFrame extends IOException {
        private static final long serialVersionUID = 1L;

        InvalidFrame(String message) {
            super(message);
        }
    }
}
