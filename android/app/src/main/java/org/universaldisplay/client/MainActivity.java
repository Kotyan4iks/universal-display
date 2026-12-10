package org.universaldisplay.client;

import android.app.Activity;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageManager;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Insets;
import android.graphics.Typeface;
import android.graphics.Bitmap;
import android.hardware.display.DisplayManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.text.Editable;
import android.text.InputFilter;
import android.text.InputType;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputMethodManager;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.window.OnBackInvokedDispatcher;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.atomic.AtomicReference;

public final class MainActivity extends Activity implements ClientSession.Listener {
    private static final String INTENT_INVITATION = "ud_invite";
    private static final int SCAN_INVITATION = 10;
    private static final int MAX_INVITATION_LENGTH = 160;
    private static final int FORM_BACKGROUND = 0xff111a25;
    private static final int SECONDARY_TEXT = 0xffbdccde;

    private final Handler main = new Handler(Looper.getMainLooper());
    private final ExecutorService network = Executors.newSingleThreadExecutor(action -> new Thread(action, "UniversalDisplay-Session"));
    private final ScheduledThreadPoolExecutor deadlines = new ScheduledThreadPoolExecutor(1,
        action -> new Thread(action, "UniversalDisplay-Deadlines"));
    private final Object frames = new Object();
    private ClientSession frameOwner;
    private Bitmap pendingFrame;
    private boolean framePending;
    private boolean framePosted;

    private final BroadcastReceiver battery = new BroadcastReceiver() {
        @Override public void onReceive(Context context, Intent intent) {
            capabilities.updateBattery(intent);
        }
    };
    private final DisplayManager.DisplayListener displays = new DisplayManager.DisplayListener() {
        @Override public void onDisplayAdded(int displayId) { }
        @Override public void onDisplayRemoved(int displayId) { }
        @Override public void onDisplayChanged(int displayId) {
            capabilities.updateDisplay(MainActivity.this);
        }
    };

    private DeviceCapabilities capabilities;
    private ClientPreferences preferences;
    private AtomicReference<ConnectionTarget> selected;
    private ClientSession session;
    private ClientSession.Stage stage;
    private boolean foreground;
    private boolean hasCamera;
    private boolean hasPicture;
    private boolean overlayOpen;
    private boolean immersive;

    private FrameLayout root;
    private ImageView image;
    private ScrollView setup;
    private LinearLayout form;
    private TextView status;
    private EditText invitation;
    private Button connect;
    private Button scan;
    private Button disconnect;
    private TextView presentationHelp;
    private FrameLayout overlay;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        preferences = new ClientPreferences(this);
        capabilities = new DeviceCapabilities(this);
        hasCamera = getPackageManager().hasSystemFeature(PackageManager.FEATURE_CAMERA_ANY);
        deadlines.setRemoveOnCancelPolicy(true);
        createViews();
        String initialStatus = getString(preferences.loadTrusted() == null ? R.string.add_invitation : R.string.saved_connection);
        status.setText(initialStatus);
        acceptIntent(getIntent());
        updateButtons();
        if (Build.VERSION.SDK_INT >= 33) {
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT, () -> {
                if (!handleBack()) {
                    finish();
                }
            });
        }
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        acceptIntent(intent);
        setIntent(intent);
        updateButtons();
    }

    @Override
    @SuppressWarnings("deprecation")
    protected void onActivityResult(int requestCode, int resultCode, Intent result) {
        super.onActivityResult(requestCode, resultCode, result);
        if (requestCode != SCAN_INVITATION || result == null || session != null) {
            return;
        }
        if (resultCode == RESULT_OK) {
            String decoded = QrInvitation.canonical(result.getStringExtra(QrScanActivity.EXTRA_INVITATION));
            result.removeExtra(QrScanActivity.EXTRA_INVITATION);
            if (decoded != null) {
                prefillInvitation(decoded);
            }
        } else {
            int message = result.getIntExtra(QrScanActivity.EXTRA_ERROR, 0);
            if (message == R.string.camera_permission_denied || message == R.string.camera_unavailable) {
                status.setText(message);
            }
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        foreground = true;
        capabilities.updateDisplay(this);
        Intent reading = registerReceiver(battery, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        if (reading != null) {
            capabilities.updateBattery(reading);
        }
        getSystemService(DisplayManager.class).registerDisplayListener(displays, main);
        if (selected != null) {
            startSession();
        } else {
            updateButtons();
        }
    }

    @Override
    protected void onPause() {
        foreground = false;
        detachSession();
        if (selected != null && selected.get().pairing) {
            selected = null;
            status.setText(R.string.invitation_interrupted);
        }
        unregisterReceiver(battery);
        getSystemService(DisplayManager.class).unregisterDisplayListener(displays);
        super.onPause();
    }

    @Override
    protected void onDestroy() {
        detachSession();
        network.shutdownNow();
        deadlines.shutdownNow();
        main.removeCallbacksAndMessages(null);
        super.onDestroy();
    }

    @Override
    public void onConfigurationChanged(Configuration configuration) {
        super.onConfigurationChanged(configuration);
        updateFormWidth(configuration);
        capabilities.updateDisplay(this);
        root.requestApplyInsets();
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus && immersive) {
            applyImmersive();
        }
    }

    @Override
    @SuppressWarnings("deprecation")
    public void onBackPressed() {
        if (!handleBack()) {
            super.onBackPressed();
        }
    }

    private boolean handleBack() {
        if (hasPicture && !overlayOpen) {
            showOverlay(true);
            return true;
        }
        if (session != null) {
            disconnect();
            return true;
        }
        return false;
    }

    private void acceptIntent(Intent intent) {
        if (intent == null) {
            return;
        }
        String prefill;
        try {
            prefill = intent.getStringExtra(INTENT_INVITATION);
            intent.removeExtra(INTENT_INVITATION);
        } catch (RuntimeException invalidExtras) {
            return;
        }
        if (prefill != null && !prefill.trim().isEmpty() && prefill.length() <= MAX_INVITATION_LENGTH) {
            prefillInvitation(prefill.trim());
        }
    }

    private void prefillInvitation(String text) {
        invitation.setText(text);
        invitation.setSelection(invitation.length());
        if (session == null) {
            status.setText(R.string.invitation_ready);
        }
    }

    @SuppressWarnings("deprecation")
    private void openScanner() {
        if (foreground && session == null && hasCamera) {
            startActivityForResult(new Intent(this, QrScanActivity.class), SCAN_INVITATION);
        }
    }

    private void connect() {
        if (session != null || !foreground) {
            return;
        }
        String text = invitation.getText().toString().trim();
        ConnectionTarget target;
        try {
            target = text.isEmpty() ? preferences.loadTrusted() : ConnectionTarget.fromInvitation(text);
        } catch (IllegalArgumentException invalid) {
            status.setText(R.string.invalid_invitation);
            return;
        }
        if (target == null) {
            status.setText(R.string.add_invitation);
            updateButtons();
            return;
        }
        invitation.getText().clear();
        invitation.clearFocus();
        getSystemService(InputMethodManager.class).hideSoftInputFromWindow(invitation.getWindowToken(), 0);
        selected = new AtomicReference<>(target);
        startSession();
    }

    private void startSession() {
        session = new ClientSession(selected, preferences, capabilities, deadlines, this);
        synchronized (frames) {
            frameOwner = session;
        }
        stage = ClientSession.Stage.CONNECTING;
        status.setText(R.string.connecting);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        updateButtons();
        network.execute(session);
    }

    private void disconnect() {
        selected = null;
        detachSession();
        status.setText(R.string.disconnected);
        updateButtons();
    }

    private void detachSession() {
        ClientSession previous = session;
        session = null;
        stage = null;
        synchronized (frames) {
            frameOwner = null;
            recycleUnshown(pendingFrame);
            pendingFrame = null;
            framePending = false;
        }
        if (previous != null) {
            previous.close();
        }
        showFrame(null);
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }

    @Override
    public void onState(ClientSession source, ClientSession.Stage next, int message, String transport) {
        main.post(() -> {
            if (source != session || !foreground) {
                return;
            }
            if (next == ClientSession.Stage.STOPPED) {
                selected = null;
                detachSession();
            } else {
                stage = next;
            }
            status.setText(transport == null ? getString(message) : getString(message, transport));
            updateButtons();
        });
    }

    @Override
    public void onFrame(ClientSession source, Bitmap frame) {
        synchronized (frames) {
            if (source != frameOwner) {
                recycleUnshown(frame);
                return;
            }
            recycleUnshown(pendingFrame);
            pendingFrame = frame;
            framePending = true;
            if (!framePosted) {
                framePosted = true;
                main.post(this::showPendingFrame);
            }
        }
    }

    private void showPendingFrame() {
        Bitmap frame;
        ClientSession owner;
        synchronized (frames) {
            framePosted = false;
            if (!framePending) {
                return;
            }
            frame = pendingFrame;
            owner = frameOwner;
            pendingFrame = null;
            framePending = false;
        }
        if (owner == session && foreground) {
            showFrame(frame);
        } else {
            recycleUnshown(frame);
        }
    }

    private void showFrame(Bitmap frame) {
        image.setImageBitmap(frame);
        if (hasPicture == (frame != null)) {
            return;
        }
        hasPicture = frame != null;
        image.setVisibility(hasPicture ? View.VISIBLE : View.GONE);
        setup.setVisibility(hasPicture ? View.GONE : View.VISIBLE);
        showOverlay(false);
    }

    private void showOverlay(boolean visible) {
        overlayOpen = visible && hasPicture;
        overlay.setVisibility(overlayOpen ? View.VISIBLE : View.GONE);
        boolean fullscreen = hasPicture && !overlayOpen;
        if (immersive != fullscreen) {
            immersive = fullscreen;
            applyImmersive();
        }
    }

    @SuppressWarnings("deprecation")
    private void applyImmersive() {
        if (Build.VERSION.SDK_INT >= 30) {
            WindowInsetsController controls = getWindow().getInsetsController();
            if (controls != null) {
                controls.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                if (immersive) {
                    controls.hide(WindowInsets.Type.systemBars());
                } else {
                    controls.show(WindowInsets.Type.systemBars());
                }
            }
        } else {
            getWindow().getDecorView().setSystemUiVisibility(immersive
                ? View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                : 0);
        }
        root.requestApplyInsets();
    }

    private void updateButtons() {
        boolean active = session != null;
        boolean hasInvitation = !invitation.getText().toString().trim().isEmpty();
        boolean saved = !active && preferences.loadTrusted() != null;
        invitation.setVisibility(active ? View.GONE : View.VISIBLE);
        connect.setVisibility(active ? View.GONE : View.VISIBLE);
        connect.setText(!hasInvitation && saved ? R.string.reconnect : R.string.connect);
        connect.setEnabled(hasInvitation || saved);
        scan.setVisibility(!active && hasCamera ? View.VISIBLE : View.GONE);
        disconnect.setVisibility(active ? View.VISIBLE : View.GONE);
        disconnect.setText(stage == ClientSession.Stage.CONNECTED ? R.string.disconnect : R.string.cancel);
        presentationHelp.setVisibility(stage == ClientSession.Stage.CONNECTED ? View.VISIBLE : View.GONE);
    }

    @SuppressWarnings("deprecation")
    private void createViews() {
        root = new FrameLayout(this);
        root.setBackgroundColor(Color.BLACK);
        root.setFocusableInTouchMode(true);

        image = new ImageView(this);
        image.setScaleType(ImageView.ScaleType.FIT_CENTER);
        image.setContentDescription(getString(R.string.pc_display));
        image.setVisibility(View.GONE);
        image.setOnClickListener(view -> showOverlay(!overlayOpen));
        root.addView(image, new FrameLayout.LayoutParams(-1, -1));

        setup = new ScrollView(this);
        setup.setBackgroundColor(FORM_BACKGROUND);
        setup.setFillViewport(true);
        setup.setClipToPadding(false);
        root.addView(setup, new FrameLayout.LayoutParams(-1, -1));

        FrameLayout center = new FrameLayout(this);
        setup.addView(center, new ScrollView.LayoutParams(-1, -2));
        form = new LinearLayout(this);
        form.setOrientation(LinearLayout.VERTICAL);
        form.setPadding(0, dp(22), 0, dp(22));
        center.addView(form, new FrameLayout.LayoutParams(-1, -2, Gravity.CENTER));
        updateFormWidth(getResources().getConfiguration());

        TextView title = new TextView(this);
        title.setText(R.string.app_name);
        title.setTextColor(Color.WHITE);
        title.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        title.setTextSize(34);
        title.setLetterSpacing(-0.02f);
        form.addView(title, formRow(0));

        status = secondaryText(17);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        form.addView(status, formRow(12));

        invitation = new EditText(this);
        invitation.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD | InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        invitation.setSingleLine();
        invitation.setHint(R.string.invitation_hint);
        invitation.setSaveEnabled(false);
        invitation.setFilters(new InputFilter[]{new InputFilter.LengthFilter(MAX_INVITATION_LENGTH)});
        invitation.setImeOptions(EditorInfo.IME_FLAG_NO_EXTRACT_UI | EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        if (Build.VERSION.SDK_INT >= 26) {
            invitation.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        }
        form.addView(invitation, formRow(22));

        connect = new Button(this);
        connect.setOnClickListener(view -> connect());
        form.addView(connect, formRow(14));
        scan = new Button(this);
        scan.setText(R.string.scan_invitation);
        scan.setOnClickListener(view -> openScanner());
        form.addView(scan, formRow(6));
        disconnect = new Button(this);
        disconnect.setOnClickListener(view -> disconnect());
        form.addView(disconnect, formRow(22));

        presentationHelp = secondaryText(14);
        presentationHelp.setText(R.string.presentation_controls);
        form.addView(presentationHelp, formRow(14));

        overlay = new FrameLayout(this);
        overlay.setVisibility(View.GONE);
        root.addView(overlay, new FrameLayout.LayoutParams(-1, -1));
        Button overlayDisconnect = new Button(this);
        overlayDisconnect.setText(R.string.disconnect);
        overlayDisconnect.setOnClickListener(view -> disconnect());
        FrameLayout.LayoutParams bottom = new FrameLayout.LayoutParams(-2, -2, Gravity.BOTTOM | Gravity.END);
        bottom.setMargins(dp(18), dp(18), dp(18), dp(18));
        overlay.addView(overlayDisconnect, bottom);

        invitation.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence value, int start, int count, int after) { }
            @Override public void onTextChanged(CharSequence value, int start, int before, int count) { updateButtons(); }
            @Override public void afterTextChanged(Editable value) { }
        });
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            root.setOnApplyWindowInsetsListener((view, insets) -> {
                Insets edges = insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
                Insets ime = insets.getInsets(WindowInsets.Type.ime());
                setup.setPadding(edges.left, edges.top, edges.right, Math.max(edges.bottom, ime.bottom));
                overlay.setPadding(edges.left, edges.top, edges.right, edges.bottom);
                return insets;
            });
        }
        setContentView(root);
        root.requestFocus();
    }

    private LinearLayout.LayoutParams formRow(int gap) {
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(-1, -2);
        params.topMargin = dp(gap);
        return params;
    }

    private TextView secondaryText(int size) {
        TextView text = new TextView(this);
        text.setTextColor(SECONDARY_TEXT);
        text.setTextSize(size);
        return text;
    }

    private void updateFormWidth(Configuration configuration) {
        FrameLayout.LayoutParams layout = (FrameLayout.LayoutParams) form.getLayoutParams();
        layout.width = dp(Math.min(500, Math.max(160, configuration.screenWidthDp - 48)));
        form.setLayoutParams(layout);
    }

    private int dp(int size) {
        return Math.round(size * getResources().getDisplayMetrics().density);
    }

    private static void recycleUnshown(Bitmap frame) {
        if (frame != null) {
            frame.recycle();
        }
    }
}
