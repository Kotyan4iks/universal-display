# Third-party components

| Component | Build version and use | License and provenance |
|---|---|---|
| .NET and Windows Desktop Runtime | SDK 10.0.405, self-contained runtime 10.0.16 for Windows x64 | MIT and included third-party notices. [Microsoft .NET distribution](https://dotnet.microsoft.com/download/dotnet/10.0). |
| Codecrete QR Code Generator | 3.2.1, generates an invitation locally on the PC | MIT, Manuel Bleichenbacher and upstream contributors. [Source at 6d9546e](https://github.com/manuelbl/QrCodeGenerator/tree/6d9546ee4c8fd514e9aa4a5a65ea7133ab9c19e4). |
| Android SDK | Platform 35 ext15, Build Tools 35.0.0, Platform-Tools for USB | Android SDK distribution terms and included notices. [Android SDK](https://developer.android.com/studio). |
| ZXing Core | 3.5.4 embedded in the Android APK, offline QR decode | Apache-2.0. APK includes `assets/ZXing-LICENSE.txt`. [ZXing source](https://github.com/zxing/zxing/tree/zxing-3.5.4). |
| FFmpeg | Verified 9.1 n9.1-16-gc287508b84 and fallback 8.1.4 n8.1.4-6-gb017be31ff, separate LGPL executables | GPL and nonfree configurations are excluded from the selected build variant. [Exact FFmpeg source](https://github.com/FFmpeg/FFmpeg/tree/c287508b84) and [Windows build recipe](https://github.com/FFmpeg-Builds/FFmpeg-Builds). |
| Ruffle | 0.8.0, self-hosted WebAssembly package used by the PC only | MIT OR Apache-2.0. [Source and licenses](https://github.com/ruffle-rs/ruffle/tree/v0.8.0). |
| Microsoft Edge | 158.0.4370.61 during testing, installed separately | Microsoft Edge terms. [Microsoft Edge](https://www.microsoft.com/edge). |

The Windows ZIP carries the Host application, Codecrete and .NET runtime files. Android SDK, FFmpeg, Ruffle, and Edge are provisioned separately. The verified download sources and digests for project-local dependencies are in `scripts/toolchain.json`.

## Codecrete QR Code Generator

Copyright (c) Manuel Bleichenbacher and contributors.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the “Software”), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED “AS IS”, WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
