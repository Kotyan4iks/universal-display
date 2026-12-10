package org.universaldisplay.client;

import com.google.zxing.BinaryBitmap;
import com.google.zxing.PlanarYUVLuminanceSource;
import com.google.zxing.ReaderException;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;

final class QrInvitation {
    private QrInvitation() { }

    static boolean validFrameSize(int width, int height) {
        return width > 0 && height > 0 && width <= 1280 && height <= 1280 && width * height <= 1280 * 960;
    }

    static String decode(byte[] luminance, int width, int height) {
        if (luminance == null || !validFrameSize(width, height) || luminance.length < width * height) {
            return null;
        }
        PlanarYUVLuminanceSource source = new PlanarYUVLuminanceSource(luminance, width, height, 0, 0, width, height, false);
        try {
            return canonical(new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source))).getText());
        } catch (ReaderException notAnInvitation) {
            return null;
        }
    }

    static String canonical(String text) {
        try {
            ConnectionTarget target = ConnectionTarget.fromInvitation(text);
            String expected = "ud1:" + target.address.getHostAddress() + ":" + target.port + ":" + target.pin + ":" + target.secret;
            return expected.equals(text) ? text : null;
        } catch (IllegalArgumentException notAnInvitation) {
            return null;
        }
    }
}
