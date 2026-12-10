#include "JpegEncoder.h"
#include <algorithm>
#include <cmath>

JpegEncoder::JpegEncoder(CaptureSettings const& settings) : settings_(settings)
{
    winrt::check_hresult(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER,
        IID_PPV_ARGS(factory_.put())));
}

winrt::com_ptr<IStream> JpegEncoder::Encode(UINT width, UINT height, UINT stride, BYTE* bytes)
{
    auto outputWidth = static_cast<UINT>(settings_.width);
    auto outputHeight = static_cast<UINT>(settings_.height);
    UINT imageWidth = outputWidth;
    UINT imageHeight = outputHeight;
    if (settings_.scale == CaptureScale::Fit)
    {
        double scale = std::min(double(outputWidth) / width, double(outputHeight) / height);
        imageWidth = std::clamp(static_cast<UINT>(std::lround(width * scale)), 1u, outputWidth);
        imageHeight = std::clamp(static_cast<UINT>(std::lround(height * scale)), 1u, outputHeight);
    }

    winrt::com_ptr<IWICBitmap> bitmap;
    winrt::check_hresult(factory_->CreateBitmapFromMemory(width, height, GUID_WICPixelFormat32bppBGR,
        stride, stride * height, bytes, bitmap.put()));
    auto source = bitmap.as<IWICBitmapSource>();
    if (width != imageWidth || height != imageHeight)
    {
        winrt::com_ptr<IWICBitmapScaler> scaler;
        winrt::check_hresult(factory_->CreateBitmapScaler(scaler.put()));
        winrt::check_hresult(scaler->Initialize(source.get(), imageWidth, imageHeight, WICBitmapInterpolationModeFant));
        source = scaler.as<IWICBitmapSource>();
    }

    winrt::com_ptr<IWICFormatConverter> converter;
    winrt::check_hresult(factory_->CreateFormatConverter(converter.put()));
    winrt::check_hresult(converter->Initialize(source.get(), GUID_WICPixelFormat24bppBGR,
        WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom));

    winrt::com_ptr<IStream> output;
    winrt::check_hresult(CreateStreamOnHGlobal(nullptr, TRUE, output.put()));
    winrt::com_ptr<IWICBitmapEncoder> encoder;
    winrt::check_hresult(factory_->CreateEncoder(GUID_ContainerFormatJpeg, nullptr, encoder.put()));
    winrt::check_hresult(encoder->Initialize(output.get(), WICBitmapEncoderNoCache));

    winrt::com_ptr<IWICBitmapFrameEncode> frame;
    winrt::com_ptr<IPropertyBag2> properties;
    winrt::check_hresult(encoder->CreateNewFrame(frame.put(), properties.put()));
    wchar_t qualityName[] = L"ImageQuality";
    PROPBAG2 property{};
    property.pstrName = qualityName;
    VARIANT value{};
    value.vt = VT_R4;
    value.fltVal = static_cast<float>(settings_.quality) / 100;
    winrt::check_hresult(properties->Write(1, &property, &value));
    winrt::check_hresult(frame->Initialize(properties.get()));
    winrt::check_hresult(frame->SetSize(outputWidth, outputHeight));
    WICPixelFormatGUID pixelFormat = GUID_WICPixelFormat24bppBGR;
    winrt::check_hresult(frame->SetPixelFormat(&pixelFormat));
    if (!IsEqualGUID(pixelFormat, GUID_WICPixelFormat24bppBGR))
        throw winrt::hresult_error(E_FAIL, L"The JPEG encoder did not accept BGR pixels.");

    if (imageWidth == outputWidth && imageHeight == outputHeight)
    {
        winrt::check_hresult(frame->WriteSource(converter.get(), nullptr));
    }
    else
    {
        UINT rowBytes = outputWidth * 3;
        UINT pixelBytes = rowBytes * outputHeight;
        UINT x = (outputWidth - imageWidth) / 2;
        UINT y = (outputHeight - imageHeight) / 2;
        paddedPixels_.assign(static_cast<size_t>(pixelBytes) + rowBytes, 0);
        winrt::check_hresult(converter->CopyPixels(nullptr, rowBytes, rowBytes * imageHeight,
            paddedPixels_.data() + y * rowBytes + x * 3));
        winrt::check_hresult(frame->WritePixels(outputHeight, rowBytes, pixelBytes, paddedPixels_.data()));
    }

    winrt::check_hresult(frame->Commit());
    winrt::check_hresult(encoder->Commit());
    return output;
}
