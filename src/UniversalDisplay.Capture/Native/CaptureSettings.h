#pragma once

enum class CaptureScale : int
{
    Fit,
    Crop,
    Stretch
};

// Matches WindowsCapture.NativeSettings.
struct CaptureSettings
{
    int width;
    int height;
    int framesPerSecond;
    int quality;
    CaptureScale scale;
    int includeCursor;
    double x;
    double y;
    double regionWidth;
    double regionHeight;
};

static_assert(sizeof(CaptureSettings) == 56);
