package org.universaldisplay.client;

import com.google.zxing.BarcodeFormat;
import com.google.zxing.common.BitMatrix;
import com.google.zxing.qrcode.QRCodeWriter;
import java.awt.image.BufferedImage;
import java.io.File;
import javax.imageio.ImageIO;

public final class QrInvitationTests {
    private static final String INVITATION = "ud1:127.0.0.1:43117:AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8:ICEiIyQlJicoKSorLC0uLzAxMjM0NTY3ODk6Ozw9Pj8";

    public static void main(String[] args) throws Exception {
        require(INVITATION.equals(decodeFixture(luminanceFor(INVITATION), 320, 320)), "canonical QR invitation");
        require(decodeFixture(luminanceFor("https://example.invalid/"), 320, 320) == null, "URL QR is rejected");
        require(decodeFixture(luminanceFor(INVITATION.replace(":43117:", ":043117:")), 320, 320) == null, "invalid port QR is rejected");
        require(decodeFixture(luminanceFor(INVITATION.replace(":43117:", ":0431:")), 320, 320) == null, "noncanonical port QR is rejected");
        require(decodeFixture(luminanceFor(" " + INVITATION), 320, 320) == null, "noncanonical invitation whitespace is rejected");
        require(decodeFixture(new byte[8], 320, 320) == null, "short frame is rejected");
        require(decodeFixture(new byte[1_500_000], 1500, 1000) == null, "oversized frame is rejected");
        if (args.length == 2) {
            BufferedImage image = ImageIO.read(new File(args[0]));
            require(image != null, "read Host QR PNG");
            int width = image.getWidth();
            int height = image.getHeight();
            byte[] luminance = new byte[width * height];
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    int rgb = image.getRGB(x, y);
                    int r = (rgb >> 16) & 0xff;
                    int g = (rgb >> 8) & 0xff;
                    int b = rgb & 0xff;
                    luminance[y * width + x] = (byte) ((r + g * 2 + b) / 4);
                }
            }
            require(args[1].equals(decodeFixture(luminance, width, height)), "QRCoder Host image decoded exactly");
            System.out.println("Passed Windows Host QR PNG decoding with the Android invitation decoder.");
        }
        System.out.println("Passed 7 offline QR invitation checks.");
    }

    private static String decodeFixture(byte[] luminance, int width, int height) {
        return QrInvitation.decode(luminance, width, height);
    }

    private static byte[] luminanceFor(String contents) throws Exception {
        BitMatrix qr = new QRCodeWriter().encode(contents, BarcodeFormat.QR_CODE, 320, 320);
        byte[] image = new byte[320 * 320];
        for (int y = 0; y < 320; y++) {
            for (int x = 0; x < 320; x++) {
                image[y * 320 + x] = qr.get(x, y) ? 0 : (byte) 255;
            }
        }
        return image;
    }

    private static void require(boolean actual, String check) {
        if (!actual) throw new AssertionError(check);
    }
}
