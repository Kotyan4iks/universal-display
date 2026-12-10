package org.universaldisplay.client;

import android.app.Activity;
import android.app.ActivityManager;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.media.AudioDeviceInfo;
import android.media.AudioManager;
import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import android.os.BatteryManager;
import android.os.Build;
import android.provider.Settings;
import android.util.DisplayMetrics;
import android.view.Display;
import android.view.Surface;
import java.util.Arrays;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

final class DeviceCapabilities {
    static final String VERSION = "0.1.0";

    private final Context context;
    private volatile long revision;
    private volatile Screen screen = new Screen();
    private volatile Integer battery;
    private JSONObject diagnostics;

    DeviceCapabilities(Context context) {
        this.context = context.getApplicationContext();
    }

    // Display and battery callbacks publish snapshots from the Activity thread.
    @SuppressWarnings("deprecation")
    void updateDisplay(Activity activity) {
        Screen next = new Screen();
        next.metrics.setTo(activity.getResources().getDisplayMetrics());
        int orientation = activity.getResources().getConfiguration().orientation;
        if (orientation == Configuration.ORIENTATION_LANDSCAPE) {
            next.orientation = "landscape";
        } else if (orientation == Configuration.ORIENTATION_PORTRAIT) {
            next.orientation = "portrait";
        }
        Display display = activity.getWindowManager().getDefaultDisplay();
        if (display != null) {
            display.getRealMetrics(next.metrics);
            next.refreshHz = display.getRefreshRate();
            next.modes = display.getSupportedModes();
            Display.HdrCapabilities hdr = display.getHdrCapabilities();
            if (hdr != null) {
                next.hdrTypes = hdr.getSupportedHdrTypes();
            }
            switch (display.getRotation()) {
                case Surface.ROTATION_90: next.rotationDegrees = 90; break;
                case Surface.ROTATION_180: next.rotationDegrees = 180; break;
                case Surface.ROTATION_270: next.rotationDegrees = 270; break;
                default: next.rotationDegrees = 0;
            }
        }
        screen = next;
        revision++;
    }

    void updateBattery(Intent reading) {
        int level = reading.getIntExtra(BatteryManager.EXTRA_LEVEL, -1);
        int scale = reading.getIntExtra(BatteryManager.EXTRA_SCALE, 0);
        boolean present = reading.getBooleanExtra(BatteryManager.EXTRA_PRESENT, true);
        Integer percent = present && level >= 0 && scale >= level && scale > 0 ? Math.round(100f * level / scale) : null;
        if (percent == null ? battery != null : !percent.equals(battery)) {
            battery = percent;
            revision++;
        }
    }

    long revision() {
        return revision;
    }

    JSONObject snapshot() throws JSONException {
        if (diagnostics == null) {
            diagnostics = collectDiagnostics();
        }
        Screen current = screen;
        Integer charge = battery;
        JSONObject data = new JSONObject()
            .put("manufacturer", known(Build.MANUFACTURER))
            .put("model", known(Build.MODEL))
            .put("name", deviceName())
            .put("androidVersion", known(Build.VERSION.RELEASE))
            .put("apiLevel", Build.VERSION.SDK_INT)
            .put("clientVersion", VERSION)
            .put("abis", new JSONArray(Arrays.asList(Build.SUPPORTED_ABIS)))
            .put("width", current.metrics.widthPixels)
            .put("height", current.metrics.heightPixels)
            .put("densityDpi", current.metrics.densityDpi)
            .put("refreshHz", positive(current.refreshHz))
            .put("orientation", current.orientation)
            .put("batteryPercent", charge == null ? JSONObject.NULL : charge)
            .put("display", displayDiagnostics(current));
        for (String key : new String[]{"hardware", "audio", "codecs", "features"}) {
            data.put(key, diagnostics.opt(key));
        }
        return data;
    }

    private Object deviceName() {
        try {
            String name = Settings.Global.getString(context.getContentResolver(), "device_name");
            if (name != null && !name.trim().isEmpty()) {
                return name.substring(0, Math.min(120, name.length()));
            }
        } catch (SecurityException unavailable) {
            // Some Android builds restrict the configured name.
        }
        return known(Build.MODEL);
    }

    private JSONObject collectDiagnostics() throws JSONException {
        JSONObject hardware = new JSONObject()
            .put("hardware", known(Build.HARDWARE))
            .put("board", known(Build.BOARD))
            .put("availableProcessors", Runtime.getRuntime().availableProcessors());
        if (Build.VERSION.SDK_INT >= 31) {
            hardware.put("socManufacturer", known(Build.SOC_MANUFACTURER));
            hardware.put("socModel", known(Build.SOC_MODEL));
        }
        ActivityManager activity = context.getSystemService(ActivityManager.class);
        if (activity != null) {
            ActivityManager.MemoryInfo memory = new ActivityManager.MemoryInfo();
            activity.getMemoryInfo(memory);
            hardware.put("totalMemoryBytes", memory.totalMem);
            hardware.put("lowRamDevice", activity.isLowRamDevice());
        }

        int minimumBuffer = PcmPlayer.minimumBufferBytes();
        JSONObject audio = new JSONObject();
        if (minimumBuffer > 0) {
            audio.put("pcm16Stereo48kMinBufferBytes", minimumBuffer);
        }
        AudioManager manager = context.getSystemService(AudioManager.class);
        if (manager != null) {
            audio.put("nativeOutputSampleRate", positiveInteger(manager.getProperty(AudioManager.PROPERTY_OUTPUT_SAMPLE_RATE)));
            audio.put("nativeFramesPerBuffer", positiveInteger(manager.getProperty(AudioManager.PROPERTY_OUTPUT_FRAMES_PER_BUFFER)));
            JSONArray outputs = new JSONArray();
            for (AudioDeviceInfo device : manager.getDevices(AudioManager.GET_DEVICES_OUTPUTS)) {
                outputs.put(device.getType());
            }
            audio.put("outputDeviceTypes", outputs);
        }

        PackageManager packages = context.getPackageManager();
        JSONObject features = new JSONObject()
            .put("wifi", systemFeature(packages, PackageManager.FEATURE_WIFI))
            .put("usbAccessory", systemFeature(packages, PackageManager.FEATURE_USB_ACCESSORY))
            .put("usbHost", systemFeature(packages, PackageManager.FEATURE_USB_HOST))
            .put("touchscreen", systemFeature(packages, PackageManager.FEATURE_TOUCHSCREEN))
            .put("bluetooth", systemFeature(packages, PackageManager.FEATURE_BLUETOOTH))
            .put("camera", systemFeature(packages, PackageManager.FEATURE_CAMERA_ANY))
            .put("microphone", systemFeature(packages, PackageManager.FEATURE_MICROPHONE))
            .put("pngJpegPresentation", feature("Supported", "Android BitmapFactory"));
        if (minimumBuffer > 0) {
            features.put("pcmPlayback", feature("Supported", "AudioTrack reported a stereo PCM 16-bit 48 kHz buffer"));
        } else if (minimumBuffer == android.media.AudioTrack.ERROR_BAD_VALUE) {
            features.put("pcmPlayback", feature("Unsupported", "AudioTrack rejected the transport audio format"));
        } else {
            features.put("pcmPlayback", feature("Unknown", "AudioTrack returned no buffer size"));
        }

        return new JSONObject().put("hardware", hardware).put("audio", audio)
            .put("codecs", codecDiagnostics()).put("features", features);
    }

    private static JSONObject displayDiagnostics(Screen current) throws JSONException {
        JSONArray modes = new JSONArray();
        for (Display.Mode mode : current.modes) {
            modes.put(new JSONObject().put("width", mode.getPhysicalWidth())
                .put("height", mode.getPhysicalHeight()).put("refreshHz", positive(mode.getRefreshRate())));
        }
        JSONArray hdrTypes = new JSONArray();
        for (int type : current.hdrTypes) {
            hdrTypes.put(type);
        }
        return new JSONObject().put("rotationDegrees", current.rotationDegrees)
            .put("modes", modes).put("hdrTypes", hdrTypes);
    }

    private static JSONObject codecDiagnostics() throws JSONException {
        JSONObject result = new JSONObject();
        JSONArray decoders = new JSONArray();
        try {
            for (MediaCodecInfo codec : new MediaCodecList(MediaCodecList.REGULAR_CODECS).getCodecInfos()) {
                if (!codec.isEncoder()) {
                    decoders.put(new JSONObject().put("name", codec.getName())
                        .put("mimeTypes", new JSONArray(Arrays.asList(codec.getSupportedTypes()))));
                }
                if (decoders.length() == 64) {
                    result.put("truncated", true);
                    break;
                }
            }
            result.put("decoders", decoders);
        } catch (RuntimeException unavailable) {
            // An unavailable codec service does not prevent display or pairing.
        }
        return result;
    }

    private static JSONObject systemFeature(PackageManager packages, String name) throws JSONException {
        return feature(packages.hasSystemFeature(name) ? "Supported" : "Unsupported", name);
    }

    private static JSONObject feature(String state, String detail) throws JSONException {
        return new JSONObject().put("state", state).put("detail", detail);
    }

    private static Object positive(float value) {
        return value > 0 && !Float.isInfinite(value) ? value : JSONObject.NULL;
    }

    private static Integer positiveInteger(String value) {
        try {
            int number = Integer.parseInt(value);
            return number > 0 ? number : null;
        } catch (NumberFormatException unavailable) {
            return null;
        }
    }

    private static Object known(String value) {
        return value == null || value.isEmpty() || value.equals(Build.UNKNOWN) ? JSONObject.NULL : value;
    }

    private static final class Screen {
        final DisplayMetrics metrics = new DisplayMetrics();
        String orientation = "unknown";
        float refreshHz;
        Object rotationDegrees = JSONObject.NULL;
        Display.Mode[] modes = new Display.Mode[0];
        int[] hdrTypes = new int[0];
    }
}
