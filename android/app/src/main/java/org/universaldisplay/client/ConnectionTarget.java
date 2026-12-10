package org.universaldisplay.client;

import java.net.InetAddress;
import java.net.UnknownHostException;

final class ConnectionTarget {
    private static final String BASE64URL = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    final InetAddress address;
    final int port;
    final String pin;
    final String secret;
    final boolean pairing;
    private final byte[] decodedPin;

    private ConnectionTarget(String ipv4, int port, String pin, String secret, boolean pairing) {
        if (port < 1 || port > 65_535 || pin == null || secret == null || (!pairing && pin.equals(secret))) {
            throw new IllegalArgumentException("Invalid connection target");
        }
        this.address = parseAddress(ipv4);
        this.port = port;
        this.pin = pin;
        this.secret = secret;
        this.pairing = pairing;
        this.decodedPin = decodeToken(pin);
        decodeToken(secret);
    }

    static ConnectionTarget fromInvitation(String text) {
        if (text == null || text.length() > 160) {
            throw new IllegalArgumentException("Invalid invitation");
        }
        String[] fields = text.trim().split(":", -1);
        if (fields.length != 5 || !fields[0].equals("ud1")) {
            throw new IllegalArgumentException("Invalid invitation");
        }
        return new ConnectionTarget(fields[1], decimal(fields[2], 5), fields[3], fields[4], true);
    }

    static ConnectionTarget trusted(String ipv4, int port, String pin, String credential) {
        return new ConnectionTarget(ipv4, port, pin, credential, false);
    }

    ConnectionTarget withCredential(String credential) {
        if (!pairing || secret.equals(credential)) {
            throw new IllegalArgumentException("Invalid credential");
        }
        return trusted(address.getHostAddress(), port, pin, credential);
    }

    byte[] pinBytes() {
        return decodedPin.clone();
    }

    private static InetAddress parseAddress(String host) {
        if (host == null || host.length() > 15) {
            throw new IllegalArgumentException("Invalid IPv4 address");
        }
        String[] octets = host.split("\\.", -1);
        if (octets.length != 4) {
            throw new IllegalArgumentException("Invalid IPv4 address");
        }
        byte[] address = new byte[4];
        for (int i = 0; i < address.length; i++) {
            String octet = octets[i];
            int value = decimal(octet, 3);
            if (value > 255 || (octet.length() > 1 && octet.charAt(0) == '0')) {
                throw new IllegalArgumentException("Invalid IPv4 address");
            }
            address[i] = (byte) value;
        }
        try {
            return InetAddress.getByAddress(address);
        } catch (UnknownHostException error) {
            throw new AssertionError(error);
        }
    }

    private static int decimal(String text, int maxLength) {
        if (text.isEmpty() || text.length() > maxLength) {
            throw new IllegalArgumentException("Invalid decimal field");
        }
        int value = 0;
        for (int i = 0; i < text.length(); i++) {
            int digit = text.charAt(i) - '0';
            if (digit < 0 || digit > 9) {
                throw new IllegalArgumentException("Invalid decimal field");
            }
            value = value * 10 + digit;
        }
        return value;
    }

    // java.util.Base64 starts at Android API 26. The wire uses one fixed-size token encoding.
    private static byte[] decodeToken(String text) {
        if (text.length() != 43) {
            throw new IllegalArgumentException("Invalid token size");
        }
        byte[] bytes = new byte[32];
        int bits = 0;
        int buffer = 0;
        int offset = 0;
        for (int i = 0; i < text.length(); i++) {
            int value = BASE64URL.indexOf(text.charAt(i));
            if (value < 0) {
                throw new IllegalArgumentException("Invalid token encoding");
            }
            buffer = (buffer << 6) | value;
            bits += 6;
            if (bits >= 8) {
                bits -= 8;
                bytes[offset++] = (byte) (buffer >>> bits);
            }
        }
        if ((buffer & 3) != 0) {
            throw new IllegalArgumentException("Invalid token padding bits");
        }
        return bytes;
    }
}
