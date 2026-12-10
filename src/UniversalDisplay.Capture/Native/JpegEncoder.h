#pragma once

#include <Windows.h>
#include <wincodec.h>
#include <winrt/base.h>
#include <vector>
#include "CaptureSettings.h"

class JpegEncoder
{
public:
    explicit JpegEncoder(CaptureSettings const& settings);
    winrt::com_ptr<IStream> Encode(UINT width, UINT height, UINT stride, BYTE* bytes);

private:
    CaptureSettings const& settings_;
    winrt::com_ptr<IWICImagingFactory> factory_;
    std::vector<BYTE> paddedPixels_;
};
