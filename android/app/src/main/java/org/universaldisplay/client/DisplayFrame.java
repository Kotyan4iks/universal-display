package org.universaldisplay.client;

import android.graphics.Bitmap;
import android.graphics.BitmapFactory;

final class DisplayFrame {
    private static final int MAX_SOURCE_EDGE = 8192;
    private static final long MAX_SOURCE_PIXELS = 32L * 1024 * 1024;
    private static final int MAX_DECODED_EDGE = 4096;
    private static final long MAX_DECODED_PIXELS = 3L * 1024 * 1024;

    private DisplayFrame() { }

    static Bitmap decode(byte[] payload) throws WireProtocol.InvalidFrame {
        BitmapFactory.Options bounds = new BitmapFactory.Options();
        bounds.inJustDecodeBounds = true;
        BitmapFactory.decodeByteArray(payload, 0, payload.length, bounds);
        int width = bounds.outWidth;
        int height = bounds.outHeight;
        boolean recognized = "image/png".equals(bounds.outMimeType) || "image/jpeg".equals(bounds.outMimeType);
        if (!recognized || width <= 0 || height <= 0 || width > MAX_SOURCE_EDGE || height > MAX_SOURCE_EDGE
                || (long) width * height > MAX_SOURCE_PIXELS) {
            throw new WireProtocol.InvalidFrame("Unsupported image format or dimensions");
        }

        BitmapFactory.Options options = new BitmapFactory.Options();
        options.inScaled = false;
        options.inPreferredConfig = Bitmap.Config.ARGB_8888;
        options.inSampleSize = 1;
        while (exceedsDecodedLimit(divideUp(width, options.inSampleSize), divideUp(height, options.inSampleSize))) {
            options.inSampleSize *= 2;
        }
        Bitmap bitmap = BitmapFactory.decodeByteArray(payload, 0, payload.length, options);
        if (bitmap == null) {
            throw new WireProtocol.InvalidFrame("Unable to decode image");
        }
        if (exceedsDecodedLimit(bitmap.getWidth(), bitmap.getHeight())) {
            bitmap.recycle();
            throw new WireProtocol.InvalidFrame("Decoded image exceeded its size limit");
        }
        return bitmap;
    }

    private static boolean exceedsDecodedLimit(int width, int height) {
        return width > MAX_DECODED_EDGE || height > MAX_DECODED_EDGE || (long) width * height > MAX_DECODED_PIXELS;
    }

    private static int divideUp(int count, int divisor) {
        return (count + divisor - 1) / divisor;
    }
}
