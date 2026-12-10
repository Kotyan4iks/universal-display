# Media formats

Each support entry requires the exact decoder or runtime, fixture, source settings and observed target output. [[Roadmap]] tracks status. This table defines evidence scope and candidate paths.

| Family | Formats in scope | Evidence to collect |
| --- | --- | --- |
| Still raster | PNG, JPEG/JPG, BMP, WebP, TIFF | Decode and output size, fit/fill/stretch, rotation, alpha, color profile, malformed input |
| Still vector | SVG | Safe renderer, geometry, DPI, crop, font substitution, external references |
| Animated raster | GIF, APNG, Animated WebP, image sequences | Frame pacing, composition and disposal, finite and indefinite repeat, pause and clear |
| Flash | SWF and AS1/2 or AS3 where Ruffle supports the fixture | [[SWF Compatibility]] |
| Web and vector animation | HTML5, Lottie JSON, SVG animation | Script isolation, time and input independent of primary desktop, preview, fallback |
| Video | MP4, MKV, AVI, MOV, WebM, MPEG | Container plus video/audio codec, frame rates, seek, loop, tracks, subtitles, playback speed |
| Image on wire | PNG or JPEG under v1 | Payload bounds, last-frame preservation and idle suppression |
| Audio on wire | Initial gated stereo PCM 16-bit, 48 kHz | Clipping, mute, flush, independent routing and timestamp tests for future extensions |

See [[Image Renderer]], [[Animation Renderer]], [[Media Player]], and [[Transport v1]].
