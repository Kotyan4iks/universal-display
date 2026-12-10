using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace UniversalDisplay.Media;

internal static class FlashPlayback
{
    private const int MaximumMovieBytes = 32 * 1024 * 1024;
    private const string Origin = "http://universaldisplay.invalid";
    private const string ContentPolicy =
        "default-src 'none'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self'; " +
        "style-src 'unsafe-inline'; img-src data:; font-src data:; object-src 'none'; " +
        "worker-src 'none'; frame-src 'none'; form-action 'none'; base-uri 'none'; " +
        "frame-ancestors 'none'; sandbox allow-scripts allow-same-origin";
    private const string PermissionPolicy =
        "camera=(), microphone=(), geolocation=(), display-capture=(), usb=(), serial=(), hid=(), " +
        "bluetooth=(), clipboard-read=(), clipboard-write=(), fullscreen=(), payment=(), file-system-access=()";

    public static async Task PlayAsync(string path, MediaOutput output, MediaControls controls, Action<byte[]> onImage,
        CancellationToken token)
    {
        var ruffle = MediaTools.FindRuffle();
        var movie = await ReadMovieAsync(path, token).ConfigureAwait(false);
        var resources = new Dictionary<string, Resource>(StringComparer.Ordinal)
        {
            [Origin + "/"] = Resource.FromText("text/html; charset=utf-8", Document),
            [Origin + "/player.js"] = Resource.FromText("application/javascript; charset=utf-8", PlayerScript),
            [Origin + "/movie.swf"] = new("application/x-shockwave-flash", movie),
            [Origin + "/ruffle.js"] = await ReadAssetAsync(ruffle, "ruffle.js", "application/javascript", token)
                .ConfigureAwait(false),
            [Origin + "/ruffle_web_bg.QDRSAAAZ.wasm"] = await ReadAssetAsync(ruffle,
                "ruffle_web_bg.QDRSAAAZ.wasm", "application/wasm", token).ConfigureAwait(false),
            [Origin + "/ruffle_web-wasm_mvp_bg.UMWKJ7EM.wasm"] = await ReadAssetAsync(ruffle,
                "ruffle_web-wasm_mvp_bg.UMWKJ7EM.wasm", "application/wasm", token).ConfigureAwait(false)
        };

        await using var edge = await EdgeSession.StartAsync(token).ConfigureAwait(false);
        var targets = await edge.SendAsync("Target.getTargets", null, null, token).ConfigureAwait(false);
        var tab = targets.GetProperty("targetInfos").EnumerateArray().FirstOrDefault(
            target => target.GetProperty("type").GetString() == "page" &&
                target.GetProperty("url").GetString() == "about:blank");
        if (tab.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("The private Edge instance did not start a blank presentation tab.");
        var targetId = tab.GetProperty("targetId").GetString();
        var attached = await edge.SendAsync("Target.attachToTarget", new { targetId, flatten = true }, null, token)
            .ConfigureAwait(false);
        var session = attached.GetProperty("sessionId").GetString()!;
        await using var network = new NetworkBoundary(edge, session, resources, token);

        await edge.SendAsync("Browser.setDownloadBehavior", new { behavior = "deny" }, null, token).ConfigureAwait(false);
        await edge.SendAsync("Page.enable", null, session, token).ConfigureAwait(false);
        await edge.SendAsync("Network.setBypassServiceWorker", new { bypass = true }, session, token).ConfigureAwait(false);
        await edge.SendAsync("Network.setCacheDisabled", new { cacheDisabled = true }, session, token).ConfigureAwait(false);
        await edge.SendAsync("Fetch.enable", new { patterns = new[] { new { urlPattern = "*" } } }, session, token)
            .ConfigureAwait(false);
        await edge.SendAsync("Emulation.setDeviceMetricsOverride", new
        {
            width = output.Width, height = output.Height, deviceScaleFactor = 1, mobile = false
        }, session, token).ConfigureAwait(false);

        var navigation = await edge.SendAsync("Page.navigate", new { url = Origin + "/" }, session, token)
            .ConfigureAwait(false);
        if (navigation.TryGetProperty("errorText", out var failure))
            throw new InvalidOperationException($"Could not open the isolated Flash player: {failure.GetString()}");
        await WaitForDocumentAsync(edge, session, token).ConfigureAwait(false);
        await RequireIsolationAsync(edge, session, token).ConfigureAwait(false);
        var metadata = await EvaluateAsync(edge, session, "loadFlash()", token, awaitPromise: true).ConfigureAwait(false);
        if (metadata.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Ruffle did not read the selected SWF.");

        network.CloseResources();
        await edge.SendAsync("Network.emulateNetworkConditions", new
        {
            offline = true, latency = 0, downloadThroughput = 0, uploadThroughput = 0
        }, session, token).ConfigureAwait(false);

        var frameCount = metadata.GetProperty("numFrames").GetInt32();
        var sourceFps = metadata.GetProperty("frameRate").GetDouble();
        if (frameCount <= 0 || !double.IsFinite(sourceFps) || sourceFps <= 0)
            throw new InvalidDataException("The selected SWF does not have a playable timeline.");
        controls.SetPointerEnabled(permitted: true);
        try
        {
            await CaptureAsync(edge, session, output, controls, onImage, frameCount / sourceFps, token)
                .ConfigureAwait(false);
        }
        finally
        {
            controls.SetPointerEnabled(permitted: false);
        }
    }

    private static async Task CaptureAsync(EdgeSession edge, string session, MediaOutput output, MediaControls controls,
        Action<byte[]> onImage, double nominalDuration, CancellationToken token)
    {
        var start = controls.PlaybackSeconds;
        var captureInterval = TimeSpan.FromSeconds(1.0 / output.FrameRate);
        var captureOptions = new
        {
            format = "jpeg", quality = output.JpegQuality, fromSurface = true, captureBeyondViewport = false,
            clip = new { x = 0, y = 0, width = output.Width, height = output.Height, scale = 1 }
        };
        var lastPaused = true;
        var lastSpeed = 1.0;
        bool? lastRepeat = null;
        var rendered = false;
        var pressed = false;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var paused = controls.IsPaused;
            var speed = controls.Speed;
            var repeat = controls.Loop;
            if (speed != lastSpeed || paused != lastPaused || repeat != lastRepeat)
            {
                var rate = speed.ToString(CultureInfo.InvariantCulture);
                var isPaused = paused ? "true" : "false";
                var isRepeating = repeat ? "true" : "false";
                await EvaluateAsync(edge, session, $"setFlashControls({isPaused}, {rate}, {isRepeating})", token, awaitPromise: true)
                    .ConfigureAwait(false);
                lastSpeed = speed;
                lastPaused = paused;
                lastRepeat = repeat;
            }

            if (paused)
            {
                if (pressed)
                {
                    await DispatchPointerAsync(edge, session, output,
                        new MediaPointer(MediaPointerAction.Release, -1, -1), false, token).ConfigureAwait(false);
                    pressed = false;
                }
                await Task.Delay(20, token).ConfigureAwait(false);
                continue;
            }
            if (!controls.Loop && rendered && controls.PlaybackSeconds - start >= nominalDuration)
                return;

            var captureStarted = Stopwatch.GetTimestamp();
            foreach (var pointer in controls.TakePointerEvents())
            {
                if (controls.IsPaused)
                    break;
                if (pointer.Action == MediaPointerAction.Press && pressed ||
                    pointer.Action == MediaPointerAction.Release && !pressed)
                    continue;
                if (pointer.Action != MediaPointerAction.Move)
                    pressed = pointer.Action == MediaPointerAction.Press;
                await DispatchPointerAsync(edge, session, output, pointer, pressed, token).ConfigureAwait(false);
            }
            var response = await edge.SendAsync("Page.captureScreenshot", captureOptions, session, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!controls.IsPaused)
            {
                var image = response.GetProperty("data").GetBytesFromBase64();
                if (image.Length is < 4 or > MediaPlayer.MaximumImageBytes ||
                    image[0] != 0xff || image[1] != 0xd8 || image[^2] != 0xff || image[^1] != 0xd9)
                    throw new InvalidDataException("The isolated Flash frame is invalid or exceeds 8 MiB.");
                onImage(image);
                rendered = true;
            }
            var remaining = captureInterval - Stopwatch.GetElapsedTime(captureStarted);
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, token).ConfigureAwait(false);
        }
    }

    private static Task<JsonElement> DispatchPointerAsync(EdgeSession edge, string session, MediaOutput output,
        MediaPointer pointer, bool pressed, CancellationToken token)
    {
        var type = pointer.Action switch
        {
            MediaPointerAction.Press => "mousePressed",
            MediaPointerAction.Release => "mouseReleased",
            _ => "mouseMoved"
        };
        var moved = pointer.Action == MediaPointerAction.Move;
        return edge.SendAsync("Input.dispatchMouseEvent", new
        {
            type,
            x = pointer.X * (output.Width - 1),
            y = pointer.Y * (output.Height - 1),
            button = moved ? "none" : "left",
            buttons = pressed ? 1 : 0,
            clickCount = moved ? 0 : 1
        }, session, token);
    }

    private static async Task WaitForDocumentAsync(EdgeSession edge, string session, CancellationToken token)
    {
        var start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(10))
        {
            var ready = await EvaluateAsync(edge, session,
                "typeof loadFlash === 'function' && typeof window.RufflePlayer?.newest === 'function'", token)
                .ConfigureAwait(false);
            if (ready.ValueKind == JsonValueKind.True)
                return;
            await Task.Delay(20, token).ConfigureAwait(false);
        }
        throw new TimeoutException("Ruffle did not initialize in the isolated Edge tab.");
    }

    private static async Task RequireIsolationAsync(EdgeSession edge, string session, CancellationToken token)
    {
        const string expression = """
            (async () => {
                const results = await Promise.allSettled([
                    fetch('/blocked'),
                    fetch('http://127.0.0.1:9/blocked'),
                    fetch('file:///C:/Windows/win.ini')
                ]);
                return location.origin === 'http://universaldisplay.invalid' && !isSecureContext &&
                    !navigator.clipboard && typeof showOpenFilePicker === 'undefined' &&
                    results.every(result => result.status === 'rejected');
            })()
            """;
        var isolated = await EvaluateAsync(edge, session, expression, token, awaitPromise: true).ConfigureAwait(false);
        if (isolated.ValueKind != JsonValueKind.True)
            throw new InvalidOperationException("The Flash renderer did not pass its network and file isolation checks.");
    }

    private static async Task<JsonElement> EvaluateAsync(EdgeSession edge, string session, string expression,
        CancellationToken token, bool awaitPromise = false)
    {
        var response = await edge.SendAsync("Runtime.evaluate", new { expression, returnByValue = true, awaitPromise },
            session, token).ConfigureAwait(false);
        if (response.TryGetProperty("exceptionDetails", out var exception))
        {
            var detail = exception.TryGetProperty("exception", out var value)
                ? value.GetProperty("description").GetString()
                : exception.GetProperty("text").GetString();
            throw new InvalidOperationException($"The isolated Flash player reported an error: {detail}");
        }

        var result = response.GetProperty("result");
        return result.TryGetProperty("value", out var data) ? data : default;
    }

    private static async Task<byte[]> ReadMovieAsync(string path, CancellationToken token)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, useAsync: true);
        if (file.Length is < 8 or > MaximumMovieBytes)
            throw new InvalidDataException("Flash input must be a SWF file no larger than 32 MiB.");
        var header = new byte[8];
        await file.ReadExactlyAsync(header, token).ConfigureAwait(false);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        if (size is < 8 or > MaximumMovieBytes)
            throw new InvalidDataException("The uncompressed Flash movie exceeds the supported size.");
        var movie = new byte[size];
        header.CopyTo(movie, 0);

        if (header.AsSpan(0, 3).SequenceEqual("FWS"u8))
        {
            if (size != file.Length)
                throw new InvalidDataException("The Flash file size does not match its header.");
            await file.ReadExactlyAsync(movie.AsMemory(8), token).ConfigureAwait(false);
        }
        else if (header.AsSpan(0, 3).SequenceEqual("CWS"u8))
        {
            using var compressed = new ZLibStream(file, CompressionMode.Decompress);
            await compressed.ReadExactlyAsync(movie.AsMemory(8), token).ConfigureAwait(false);
            if (await compressed.ReadAsync(new byte[1], token).ConfigureAwait(false) != 0)
                throw new InvalidDataException("The decompressed Flash file exceeds its stated size.");
            movie[0] = (byte)'F';
        }
        else
        {
            throw new NotSupportedException("Flash playback supports FWS and zlib-compressed CWS.");
        }
        return movie;
    }

    private static async Task<Resource> ReadAssetAsync(string directory, string name, string contentType,
        CancellationToken token)
    {
        var path = Path.Combine(directory, name);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Ruffle 0.8.0 package file {name} is missing.", path);
        return new Resource(contentType, await File.ReadAllBytesAsync(path, token).ConfigureAwait(false));
    }

    private sealed record Resource(string ContentType, byte[] Body)
    {
        public static Resource FromText(string contentType, string text) => new(contentType, Encoding.UTF8.GetBytes(text));
    }

    private sealed class NetworkBoundary : IAsyncDisposable
    {
        private readonly EdgeSession _edge;
        private readonly string _session;
        private readonly Channel<JsonElement> _requests = Channel.CreateBounded<JsonElement>(32);
        private readonly CancellationTokenSource _stop;
        private readonly Task _router;
        private IReadOnlyDictionary<string, Resource>? _resources;

        public NetworkBoundary(EdgeSession edge, string session, IReadOnlyDictionary<string, Resource> resources,
            CancellationToken token)
        {
            _edge = edge;
            _session = session;
            _resources = resources;
            _stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            _edge.OnEvent = Enqueue;
            _router = RouteAsync(_stop.Token);
        }

        public void CloseResources() => Volatile.Write(ref _resources, null);

        public async ValueTask DisposeAsync()
        {
            _edge.OnEvent = null;
            _requests.Writer.TryComplete();
            await _stop.CancelAsync().ConfigureAwait(false);
            try { await _router.ConfigureAwait(false); }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            _stop.Dispose();
        }

        private void Enqueue(JsonElement message)
        {
            if (message.GetProperty("method").GetString() == "Fetch.requestPaused" &&
                message.GetProperty("sessionId").GetString() == _session &&
                !_requests.Writer.TryWrite(message.GetProperty("params").Clone()))
                _edge.Stop();
        }

        private async Task RouteAsync(CancellationToken token)
        {
            try
            {
                await foreach (var request in _requests.Reader.ReadAllAsync(token).ConfigureAwait(false))
                {
                    var requestId = request.GetProperty("requestId").GetString();
                    var details = request.GetProperty("request");
                    var url = details.GetProperty("url").GetString()!;
                    var allowed = Volatile.Read(ref _resources);
                    if (details.GetProperty("method").GetString() != "GET" || allowed is null ||
                        !allowed.TryGetValue(url, out var resource))
                    {
                        await _edge.SendAsync("Fetch.failRequest", new { requestId, errorReason = "BlockedByClient" },
                            _session, token).ConfigureAwait(false);
                        continue;
                    }

                    await _edge.SendAsync("Fetch.fulfillRequest", new
                    {
                        requestId,
                        responseCode = 200,
                        responseHeaders = new[]
                        {
                            new { name = "Content-Type", value = resource.ContentType },
                            new { name = "Content-Security-Policy", value = ContentPolicy },
                            new { name = "Permissions-Policy", value = PermissionPolicy },
                            new { name = "X-Content-Type-Options", value = "nosniff" },
                            new { name = "Cache-Control", value = "no-store" },
                            new { name = "Referrer-Policy", value = "no-referrer" }
                        },
                        body = Convert.ToBase64String(resource.Body)
                    }, _session, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch
            {
                _edge.Stop();
                throw;
            }
        }
    }

    private const string Document = """
        <!doctype html>
        <html>
        <head>
        <meta charset="utf-8">
        <style>
        html, body { margin: 0; width: 100%; height: 100%; overflow: hidden; background: black; }
        ruffle-player { display: block; width: 100%; height: 100%; }
        </style>
        <script defer src="/player.js"></script>
        <script defer src="/ruffle.js"></script>
        </head>
        <body></body>
        </html>
        """;

    private const string PlayerScript = """
        window.RufflePlayer = { config: { polyfills: false, publicPath: '/' } };
        const nativeRequest = window.requestAnimationFrame.bind(window);
        let lastTick = null;
        let emulatedTime = 0;
        let playbackSpeed = 1;
        let flashPlayer;
        let started = false;
        let timelineStart = 0;
        let timelineLimit = Infinity;
        window.requestAnimationFrame = callback => nativeRequest(timestamp => {
            if (lastTick !== null)
                emulatedTime = Math.min(timelineLimit, emulatedTime + Math.max(0, timestamp - lastTick) * playbackSpeed);
            lastTick = timestamp;
            callback(emulatedTime);
        });

        async function loadFlash() {
            const response = await fetch('/movie.swf');
            if (!response.ok)
                throw new Error('The selected SWF could not be loaded.');
            const data = new Uint8Array(await response.arrayBuffer());
            const element = window.RufflePlayer.newest().createPlayer();
            document.body.appendChild(element);
            flashPlayer = element.ruffle();
            await flashPlayer.load({
                data, swfFileName: 'movie.swf', autoplay: 'off', unmuteOverlay: 'hidden',
                allowScriptAccess: false, allowNetworking: 'none', openUrlMode: 'deny',
                allowFullscreen: false, showSwfDownload: false, contextMenu: 'off',
                splashScreen: false, preloader: false, preferredRenderer: 'canvas',
                warnOnUnsupportedContent: false, maxExecutionDuration: 5
            });
            flashPlayer.volume = 0;
            return flashPlayer.metadata;
        }

        async function setFlashControls(paused, speed, repeat) {
            playbackSpeed = speed;
            const starting = !paused && !started;
            if (starting) timelineStart = emulatedTime;
            if (repeat) {
                timelineLimit = Infinity;
            } else if (started || starting) {
                const period = 1000 * flashPlayer.metadata.numFrames / flashPlayer.metadata.frameRate;
                const cycle = Math.floor((emulatedTime - timelineStart) / period);
                timelineLimit = timelineStart + (cycle + 1) * period - 0.01;
            }
            if (paused) {
                flashPlayer.suspend();
                return;
            }
            flashPlayer.resume();
            if (starting) {
                started = true;
                emulatedTime = Math.min(timelineLimit, emulatedTime + 1000 / flashPlayer.metadata.frameRate);
                await new Promise(resolve => nativeRequest(() => nativeRequest(resolve)));
            }
        }
        """;
}
