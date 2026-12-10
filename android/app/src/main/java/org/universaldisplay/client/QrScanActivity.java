package org.universaldisplay.client;

import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.ImageFormat;
import android.graphics.Insets;
import android.hardware.Camera;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.Looper;
import android.os.SystemClock;
import android.view.Gravity;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.WindowInsets;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.io.IOException;
import java.util.List;

@SuppressWarnings("deprecation")
public final class QrScanActivity extends Activity implements SurfaceHolder.Callback {
    static final String EXTRA_INVITATION = "org.universaldisplay.client.scannedInvite";
    static final String EXTRA_ERROR = "org.universaldisplay.client.scanError";
    private static final int CAMERA_PERMISSION = 1;
    private static final long SCAN_INTERVAL_MS = 150;

    private final Handler main = new Handler(Looper.getMainLooper());
    private HandlerThread cameraThread;
    private Handler cameraWork;
    private PreviewView preview;
    private SurfaceHolder surface;
    private boolean foreground;
    private boolean permissionRequested;
    private boolean previewRequested;
    private volatile long generation;

    // The camera is opened, read and released on the same worker's looper.
    private Camera camera;
    private long nextScanTime;

    @Override protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        cameraThread = new HandlerThread("UniversalDisplay-QR-Camera");
        cameraThread.start();
        cameraWork = new Handler(cameraThread.getLooper());
        createViews();
    }

    @Override protected void onResume() {
        super.onResume();
        foreground = true;
        if (hasCameraPermission()) {
            startPreview();
        } else if (!permissionRequested) {
            permissionRequested = true;
            requestPermissions(new String[]{Manifest.permission.CAMERA}, CAMERA_PERMISSION);
        }
    }

    @Override protected void onPause() {
        foreground = false;
        stopPreview();
        super.onPause();
    }

    @Override protected void onDestroy() {
        stopPreview();
        cameraThread.quitSafely();
        main.removeCallbacksAndMessages(null);
        super.onDestroy();
    }

    @Override public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] results) {
        super.onRequestPermissionsResult(requestCode, permissions, results);
        if (requestCode == CAMERA_PERMISSION) {
            if (results.length == 0 || !hasCameraPermission()) {
                fail(R.string.camera_permission_denied);
            } else {
                startPreview();
            }
        }
    }

    @Override public void onConfigurationChanged(Configuration configuration) {
        super.onConfigurationChanged(configuration);
        stopPreview();
        startPreview();
    }

    @Override public void surfaceCreated(SurfaceHolder holder) {
        surface = holder;
        startPreview();
    }

    @Override public void surfaceChanged(SurfaceHolder holder, int format, int width, int height) { }

    @Override public void surfaceDestroyed(SurfaceHolder holder) {
        surface = null;
        stopPreview();
    }

    private boolean hasCameraPermission() {
        return checkSelfPermission(Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED;
    }

    private void startPreview() {
        if (previewRequested || !foreground || !hasCameraPermission() || surface == null || isFinishing()) {
            return;
        }
        previewRequested = true;
        long request = ++generation;
        SurfaceHolder output = surface;
        int screenRotation = getWindowManager().getDefaultDisplay().getRotation() * 90;
        cameraWork.post(() -> open(request, output, screenRotation));
    }

    private void stopPreview() {
        previewRequested = false;
        generation++;
        cameraWork.post(this::releaseCamera);
    }

    private void open(long request, SurfaceHolder output, int screenRotation) {
        if (request != generation || !output.getSurface().isValid()) {
            return;
        }
        try {
            int id = backCameraOrFirst();
            Camera.CameraInfo info = new Camera.CameraInfo();
            Camera.getCameraInfo(id, info);
            camera = Camera.open(id);
            if (request != generation) {
                releaseCamera();
                return;
            }
            Camera.Parameters parameters = camera.getParameters();
            Camera.Size size = selectPreviewSize(parameters.getSupportedPreviewSizes());
            parameters.setPreviewSize(size.width, size.height);
            parameters.setPreviewFormat(ImageFormat.NV21);
            List<String> focusModes = parameters.getSupportedFocusModes();
            if (focusModes != null && focusModes.contains(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE)) {
                parameters.setFocusMode(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE);
            }
            camera.setParameters(parameters);
            int rotation = info.facing == Camera.CameraInfo.CAMERA_FACING_FRONT
                ? (720 - info.orientation - screenRotation) % 360 : (info.orientation - screenRotation + 360) % 360;
            camera.setDisplayOrientation(rotation);
            camera.setPreviewDisplay(output);
            nextScanTime = 0;
            camera.setErrorCallback((error, failed) -> reportUnavailable(request));
            camera.setPreviewCallbackWithBuffer((frame, origin) -> scan(request, size, frame, origin));
            camera.addCallbackBuffer(new byte[size.width * size.height * ImageFormat.getBitsPerPixel(ImageFormat.NV21) / 8]);
            camera.startPreview();
            if (Camera.Parameters.FOCUS_MODE_AUTO.equals(parameters.getFocusMode())) {
                camera.autoFocus(null);
            }
            main.post(() -> {
                if (request == generation) {
                    boolean portrait = rotation % 180 != 0;
                    preview.setPreviewSize(portrait ? size.height : size.width, portrait ? size.width : size.height);
                }
            });
        } catch (IOException | RuntimeException unavailable) {
            reportUnavailable(request);
        }
    }

    private void scan(long request, Camera.Size size, byte[] frame, Camera source) {
        if (request != generation || source != camera) {
            return;
        }
        if (frame == null) {
            reportUnavailable(request);
            return;
        }
        try {
            long now = SystemClock.elapsedRealtime();
            if (now < nextScanTime) {
                return;
            }
            nextScanTime = now + SCAN_INTERVAL_MS;
            String invitation = QrInvitation.decode(frame, size.width, size.height);
            if (invitation != null) {
                releaseCamera();
                main.post(() -> {
                    if (request == generation && foreground && !isFinishing()) {
                        setResult(RESULT_OK, new Intent().putExtra(EXTRA_INVITATION, invitation));
                        finish();
                    }
                });
            }
        } catch (RuntimeException unavailable) {
            reportUnavailable(request);
        } finally {
            if (source == camera && request == generation) {
                try {
                    source.addCallbackBuffer(frame);
                } catch (RuntimeException unavailable) {
                    reportUnavailable(request);
                }
            }
        }
    }

    private void reportUnavailable(long request) {
        if (request == generation) {
            releaseCamera();
            main.post(() -> {
                if (request == generation && foreground && !isFinishing()) {
                    fail(R.string.camera_unavailable);
                }
            });
        }
    }

    private void releaseCamera() {
        Camera previous = camera;
        camera = null;
        if (previous != null) {
            try {
                previous.setPreviewCallbackWithBuffer(null);
                previous.stopPreview();
            } catch (RuntimeException alreadyLost) {
                // The camera service or surface may have closed while the app paused.
            } finally {
                previous.release();
            }
        }
    }

    private void fail(int message) {
        setResult(RESULT_CANCELED, new Intent().putExtra(EXTRA_ERROR, message));
        finish();
    }

    private static int backCameraOrFirst() {
        int count = Camera.getNumberOfCameras();
        if (count == 0) {
            throw new IllegalStateException("No camera available");
        }
        Camera.CameraInfo info = new Camera.CameraInfo();
        for (int id = 0; id < count; id++) {
            Camera.getCameraInfo(id, info);
            if (info.facing == Camera.CameraInfo.CAMERA_FACING_BACK) {
                return id;
            }
        }
        return 0;
    }

    private static Camera.Size selectPreviewSize(List<Camera.Size> supported) {
        Camera.Size best = null;
        int pixels = 0;
        for (Camera.Size candidate : supported) {
            if (QrInvitation.validFrameSize(candidate.width, candidate.height) && candidate.width * candidate.height > pixels) {
                best = candidate;
                pixels = candidate.width * candidate.height;
            }
        }
        if (best == null) {
            throw new IllegalStateException("No bounded camera preview size available");
        }
        return best;
    }

    private void createViews() {
        LinearLayout layout = new LinearLayout(this);
        layout.setOrientation(LinearLayout.VERTICAL);
        layout.setBackgroundColor(Color.BLACK);
        int margin = Math.round(16 * getResources().getDisplayMetrics().density);
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            layout.setOnApplyWindowInsetsListener((view, insets) -> {
                Insets edges = insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
                layout.setPadding(edges.left, edges.top, edges.right, edges.bottom);
                return insets;
            });
        }

        TextView instructions = new TextView(this);
        instructions.setText(R.string.scan_instructions);
        instructions.setTextSize(17);
        instructions.setTextColor(Color.WHITE);
        instructions.setPadding(margin, margin, margin, margin);
        layout.addView(instructions, new LinearLayout.LayoutParams(-1, -2));

        FrameLayout stage = new FrameLayout(this);
        layout.addView(stage, new LinearLayout.LayoutParams(-1, 0, 1));
        preview = new PreviewView();
        preview.getHolder().addCallback(this);
        stage.addView(preview, new FrameLayout.LayoutParams(-1, -1, Gravity.CENTER));

        Button cancel = new Button(this);
        cancel.setText(R.string.cancel);
        cancel.setOnClickListener(view -> finish());
        LinearLayout.LayoutParams cancelLayout = new LinearLayout.LayoutParams(-1, -2);
        cancelLayout.setMargins(margin, margin, margin, margin);
        layout.addView(cancel, cancelLayout);
        setContentView(layout);
    }

    private final class PreviewView extends SurfaceView {
        private int previewWidth;
        private int previewHeight;

        PreviewView() {
            super(QrScanActivity.this);
        }

        void setPreviewSize(int width, int height) {
            previewWidth = width;
            previewHeight = height;
            requestLayout();
        }

        @Override protected void onMeasure(int widthSpec, int heightSpec) {
            int width = MeasureSpec.getSize(widthSpec);
            int height = MeasureSpec.getSize(heightSpec);
            if (previewWidth > 0 && previewHeight > 0) {
                float scale = Math.min((float) width / previewWidth, (float) height / previewHeight);
                width = Math.round(previewWidth * scale);
                height = Math.round(previewHeight * scale);
            }
            setMeasuredDimension(width, height);
        }
    }
}
