package org.universaldisplay.client;

import android.content.Context;
import android.content.SharedPreferences;
import java.util.UUID;

final class ClientPreferences {
    private final SharedPreferences preferences;
    final String deviceId;

    ClientPreferences(Context context) {
        preferences = context.getSharedPreferences("session", Context.MODE_PRIVATE);
        String stored = preferences.getString("deviceId", null);
        if (stored == null) {
            stored = UUID.randomUUID().toString();
            preferences.edit().putString("deviceId", stored).apply();
        }
        deviceId = stored;
    }

    ConnectionTarget loadTrusted() {
        try {
            return ConnectionTarget.trusted(preferences.getString("host", null), preferences.getInt("port", 0),
                preferences.getString("pin", null), preferences.getString("credential", null));
        } catch (IllegalArgumentException | ClassCastException unreadable) {
            return null;
        }
    }

    boolean saveTrusted(ConnectionTarget target) {
        return preferences.edit()
            .putString("deviceId", deviceId)
            .putString("host", target.address.getHostAddress())
            .putInt("port", target.port)
            .putString("pin", target.pin)
            .putString("credential", target.secret)
            .commit();
    }

    void forgetRevoked(ConnectionTarget target) {
        if (target.secret.equals(preferences.getString("credential", null))) {
            preferences.edit().remove("host").remove("port").remove("pin").remove("credential").apply();
        }
    }
}
