using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Fact]
    public async Task LoadHtml_CustomResourceRequester_LoadsTheExternalStylesheet()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var height = await session.Dispatch<double>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { ResourceRequester = new StylesheetRequester() };
            var rendered = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult(renderer.Height);
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                renderer.LoadHtml("<link rel='stylesheet' href='https://cdn.test/site.css'><div>Content</div>",
                    "https://example.test/");
                return await rendered.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);

        Assert.Equal(640d, height);
    }

    [Fact]
    public async Task LoadHtmlWithProgressiveInitialization_ImageStillDownloading_PaintsPreviewBeforeInitializer()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var requester = new HeldImageRequester();
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { ResourceRequester = requester, IsScriptingEnabled = true };
            var preview = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var styledCalls = 0;
            var initializerCalls = 0;
            var previewRequests = 0;
            renderer.DocumentPreviewRendered += (_, _) => preview.TrySetResult();
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                renderer.LoadHtmlWithProgressiveInitialization(
                    "<body style='margin:0'><div style='height:100px'>Text</div><img src='https://cdn.test/held.svg' width='10' height='10'></body>",
                    "https://example.test/", (_, requestPreview, _) =>
                    {
                        Interlocked.Increment(ref initializerCalls);
                        requestPreview();
                        Interlocked.Increment(ref previewRequests);
                        return ValueTask.CompletedTask;
                    }, (_, _) => Interlocked.Increment(ref styledCalls));

                await preview.Task.WaitAsync(timeout.Token);
                Assert.Equal(1, Volatile.Read(ref styledCalls));
                Assert.Equal(0, Volatile.Read(ref initializerCalls));

                requester.Release();
                await rendered.Task.WaitAsync(timeout.Token);
                Assert.Equal(1, Volatile.Read(ref initializerCalls));
                Assert.Equal(1, Volatile.Read(ref previewRequests));
            }
            finally
            {
                requester.Release();
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task LoadHtmlWithProgressiveInitialization_SlowAndFailedStylesheets_PreviewsWithTheSlowOne()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var images = new HeldImageRequester();
        var sheets = await session.Dispatch<bool[]>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { ResourceRequester = new SlowStylesheetRequester(images), IsScriptingEnabled = true };
            var styled = new TaskCompletionSource<bool[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                // the held image keeps the load from ending, so only the early preview can report
                renderer.LoadHtmlWithProgressiveInitialization("""
                    <link rel='stylesheet' href='https://cdn.test/slow.css'><link rel='stylesheet' href='https://cdn.test/failed.css'>
                    <link rel='stylesheet' href=''><link rel='stylesheet' type='text/less' href='https://cdn.test/other.less'>
                    <div>Text</div><img src='https://cdn.test/held.svg'>
                    """, "https://example.test/", (_, _, _) => ValueTask.CompletedTask,
                    (document, _) => styled.TrySetResult([.. document.QuerySelectorAll("link")
                        .Select(link => ((TervForge.HtmlRenderer.HtmlParser.Html.Dom.IHtmlLinkElement)link).Sheet is not null)]));
                return await styled.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                images.Release();
                window.Close();
            }
        }, timeout.Token);

        Assert.Equal([true, false, false, false], sheets);
    }

    [Theory]
    [InlineData("detached", "load")]
    [InlineData("markup", "load")]
    [InlineData("template", "load")]
    [InlineData("slow", "load")]
    [InlineData("missing", "error")]
    public async Task LoadHtmlWithProgressiveInitialization_ImageMadeByScript_FiresItsEvent(string kind, string expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var images = new HeldImageRequester();
        var result = await session.Dispatch<string>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { ResourceRequester = images, IsScriptingEnabled = true };
            var fired = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                renderer.LoadHtmlWithProgressiveInitialization(
                    "<div></div><template><img src='https://cdn.test/held.svg'></template>", "https://example.test/", (document, _, _) =>
                    {
                        var host = document.QuerySelector("div")!;
                        IElement image;
                        if (kind == "markup")
                        {
                            host.InnerHtml = "<img style='visibility:hidden' src='https://cdn.test/held.svg'>";
                            image = host.FirstElementChild!;
                        }
                        else if (kind == "template")
                        {
                            host.AppendChild(document.Import(((IHtmlTemplateElement)document.QuerySelector("template")!).Content));
                            image = host.FirstElementChild!;
                        }
                        else
                        {
                            image = document.CreateElement("img");
                            image.SetAttribute("src", $"https://cdn.test/{(kind == "detached" ? "held" : kind)}.svg");

                            if (kind == "slow")
                            {
                                // a layout must leave the response alone while the element reads it
                                host.AppendChild(image);
                            }
                        }

                        void Report(object sender, TervForge.HtmlRenderer.HtmlParser.Dom.Events.Event e) =>
                            fired.TrySetResult(e.Type);
                        image.AddEventListener("load", Report);
                        image.AddEventListener("error", Report);
                        images.Release();
                        return ValueTask.CompletedTask;
                    });
                return await fired.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);

        Assert.Equal(expected, result);
    }

    // slow.css answers at once with a body that takes a while, failed.css gets no response
    private sealed class SlowStylesheetRequester(IRequester images) : BaseRequester
    {
        public override bool SupportsProtocol(string protocol) => protocol == "https";

        protected override Task<IResponse?> PerformRequestAsync(Request request, CancellationToken cancellationToken)
        {
            if (request.Address.Path == "held.svg")
                return images.RequestAsync(request, cancellationToken);
            if (request.Address.Path != "slow.css")
                return Task.FromResult<IResponse?>(null);
            var response = new DefaultResponse
            {
                Address = request.Address,
                StatusCode = System.Net.HttpStatusCode.OK,
                Content = new SlowStream("div{height:640px}"u8.ToArray()),
            };
            response.Headers["Content-Type"] = "text/css";
            return Task.FromResult<IResponse?>(response);
        }
    }

    private sealed class SlowStream(byte[] body) : System.IO.MemoryStream(body)
    {
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            await Task.Delay(200, cancellationToken);
            return Read(buffer, offset, count);
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(200, cancellationToken);
            return Read(buffer.Span);
        }
    }

    private sealed class HeldImageRequester : BaseRequester
    {
        private static readonly byte[] Svg =
            "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10'/></svg>"u8.ToArray();
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _released.TrySetResult();

        public override bool SupportsProtocol(string protocol) => protocol == "https";

        protected override async Task<IResponse?> PerformRequestAsync(Request request, CancellationToken cancellationToken)
        {
            await _released.Task.WaitAsync(cancellationToken);
            var response = new DefaultResponse
            {
                Address = request.Address,
                StatusCode = System.Net.HttpStatusCode.OK,
                Content = request.Address.Path == "slow.svg" ? new SlowStream(Svg) : new System.IO.MemoryStream(Svg),
            };
            response.Headers["Content-Type"] = request.Address.Path == "missing.svg" ? "text/html" : "image/svg+xml";
            return response;
        }
    }

    private sealed class StylesheetRequester : BaseRequester
    {
        public override bool SupportsProtocol(string protocol) => protocol == "https";

        protected override Task<IResponse?> PerformRequestAsync(Request request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = new DefaultResponse
            {
                Address = request.Address,
                StatusCode = System.Net.HttpStatusCode.OK,
                Content = new System.IO.MemoryStream("body{margin:0}div{height:640px}"u8.ToArray()),
            };
            response.Headers["Content-Type"] = "text/css";
            return Task.FromResult<IResponse?>(response);
        }
    }

    [Fact]
    public void RendererControl_ProducesAFrameInsideHeadlessWindow()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var result = session.Dispatch<(Size Size, bool HasFrame)>((Func<(Size Size, bool HasFrame)>)(() =>
        {
            var renderer = new AvaloniaHtmlRenderer
            {
                Html = """
                    <html><head><style>
                      html, body { margin: 0; padding: 0; }
                      body { background: #10182e; color: white; }
                      .card { width: 420px; margin: 20px; padding: 20px; background: #24345c; }
                      .badge { position: absolute; top: 10px; right: 12px; padding: 6px; background: #46d9e8; }
                    </style></head><body>
                      <div class='card'><h1>Headless render</h1><p>Layout reaches the Avalonia compositor.</p></div>
                      <div class='badge'>absolute</div>
                    </body></html>
                    """
            };
            var window = new Window { Width = 640, Height = 320, Content = renderer };
            window.Show();

            using var frame = window.CaptureRenderedFrame();
            var size = renderer.Bounds.Size;
            window.Close();
            return (size, frame is not null);
        }), CancellationToken.None).GetAwaiter().GetResult();

        Assert.True(result.HasFrame);
        Assert.True(result.Size.Width > 0);
        Assert.True(result.Size.Height > 0);
    }

    [Fact]
    public void RendererControl_LoadsHtmlOffTheUiThread_AndShowsOnlyTheLatest()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var height = session.Dispatch((Func<Task<double>>)(async () =>
        {
            // a height for the control to take in a scroll viewer, which measures it without one
            var renderer = new AvaloniaHtmlRenderer { MinHeight = 1, Html = Page(100) };
            var window = new Window { Width = 640, Height = 320, Content = new ScrollViewer { Content = renderer } };
            window.Show();

            // replaced while the first page may still be loading: that one must not win
            renderer.Html = Page(700);

            for (var attempt = 0; attempt < 400 && !(Math.Abs(renderer.Height - 700) <= 1); attempt++)
            {
                await Task.Delay(25);
                Dispatcher.UIThread.RunJobs();
            }

            var result = renderer.Height;
            window.Close();
            return result;
        }), CancellationToken.None).GetAwaiter().GetResult();

        Assert.InRange(height, 699, 701);
    }

    [Fact]
    public async Task LoadHtml_ResolvesLinksAgainstTheNewAddressWithUnchangedMarkup()
    {
        const string html = "<body style='margin:0'><a href='next.html' style='display:block;height:100px'>Open</a></body>";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                HtmlLinkClickedEventArgs? clicked = null;
                renderer.LinkActivated += (_, args) => clicked = args;

                async Task AssertLinkAsync(string address, string expected)
                {
                    clicked = null;
                    renderer.LoadHtml(html, address);
                    do
                    {
                        await Task.Delay(25, timeout.Token);
                        var point = renderer.TranslatePoint(new Point(12, 12), window)!.Value;
                        window.MouseDown(point, MouseButton.Left, default);
                        window.MouseUp(point, MouseButton.Left, default);
                    }
                    while (clicked is null);

                    Assert.Equal("next.html", clicked.Link);
                    Assert.Equal(expected, clicked.ResolvedLink);
                }

                await AssertLinkAsync("https://example.test/first/index.html", "https://example.test/first/next.html");
                await AssertLinkAsync("https://example.test/second/index.html", "https://example.test/second/next.html");
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task LoadHtml_InitializerFails_ReportsDocumentRenderFailure()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var failed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var rendered = false;
            renderer.DocumentRenderFailed += (_, _) => failed.TrySetResult(Dispatcher.UIThread.CheckAccess());
            renderer.DocumentRendered += (_, _) => rendered = true;
            window.Show();
            try
            {
                renderer.LoadHtml(Page(100), "https://example.test/",
                    (_, _) => throw new InvalidOperationException("Document setup failed."));

                Assert.True(await failed.Task.WaitAsync(timeout.Token));
                Assert.False(rendered);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task LoadHtml_InitializerChangesTheDom_WorkerChangesAreInFirstLayout()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var result = await session.Dispatch((Func<Task<(bool OnUiThread, double Height)>>)(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var initialized = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            window.Show();
            try
            {
                renderer.LoadHtml(Page(100), "https://example.test/", (document, _) =>
                {
                    document.QuerySelector("div")!.SetAttribute("style", "height: 640px");
                    initialized.SetResult(Dispatcher.UIThread.CheckAccess());
                });

                var onUiThread = await initialized.Task.WaitAsync(timeout.Token);
                while (double.IsNaN(renderer.Height))
                    await Task.Delay(25, timeout.Token);

                return (onUiThread, renderer.Height);
            }
            finally
            {
                window.Close();
            }
        }), timeout.Token);

        Assert.False(result.OnUiThread);
        Assert.InRange(result.Height, 639, 641);
    }

    [Fact]
    public async Task LoadHtmlWithProgressiveInitialization_ReplacedDocument_CancelsTheObsoleteInitializer()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var previewLayout = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstLayout = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentPreviewRendered += (_, _) => previewLayout.TrySetResult(renderer.Height);
            renderer.DocumentRendered += (_, _) => firstLayout.TrySetResult(renderer.Height);
            window.Show();
            try
            {
                const string previewHtml = "<body style='margin:0'><div style='height:100px'>Preview</div></body>";
                renderer.LoadHtmlWithProgressiveInitialization(previewHtml, "https://example.test/slow", async (_, preview, token) =>
                {
                    preview();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    }
                    finally
                    {
                        if (token.IsCancellationRequested)
                            cancelled.TrySetResult();
                    }
                });
                Assert.InRange(await previewLayout.Task.WaitAsync(timeout.Token), 99, 101);
                Assert.False(firstLayout.Task.IsCompleted);

                renderer.LoadHtml(Page(640), "https://example.test/ready");

                await cancelled.Task.WaitAsync(timeout.Token);
                Assert.InRange(await firstLayout.Task.WaitAsync(timeout.Token), 639, 641);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task StopPendingLoad_PreviewVisible_KeepsPreviewAndAllowsReload()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var previewReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentPreviewRendered += (_, _) => previewReady.TrySetResult();
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            window.Show();
            try
            {
                var html = Page(640);
                const string address = "https://example.test/";
                renderer.LoadHtmlWithProgressiveInitialization(html, address, async (_, preview, token) =>
                {
                    preview();
                    // Not a token.Register callback: Cancel can run this method's end inline first, and the
                    // disposed registration then never fires.
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    }
                    catch (OperationCanceledException)
                    {
                        canceled.TrySetResult();
                        throw;
                    }
                });
                await previewReady.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var previewHeight = renderer.Bounds.Height;

                renderer.StopPendingLoad();
                await canceled.Task.WaitAsync(timeout.Token);
                window.Width = 450;
                window.UpdateLayout();

                Assert.Equal(previewHeight, renderer.Bounds.Height);
                Assert.False(rendered.Task.IsCompleted);
                renderer.LoadHtml(html, address);
                await rendered.Task.WaitAsync(timeout.Token);
                Assert.Equal(640d, renderer.Height);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task LoadHtmlWithProgressiveInitialization_LongPage_UsesViewportUntilInteractiveLayout()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var finishInitialization = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var previewHeight = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fullHeight = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentPreviewRendered += (_, _) =>
                previewHeight.TrySetResult(double.IsNaN(renderer.Height) ? renderer.Bounds.Height : renderer.Height);
            renderer.DocumentRendered += (_, _) => fullHeight.TrySetResult(renderer.Height);
            window.Show();
            try
            {
                var html = "<body style='margin:0'><div style='height:100px'>First row</div>" +
                    string.Concat(Enumerable.Repeat("<div style='height:50px'>Another row</div>", 50)) + "</body>";
                renderer.LoadHtmlWithProgressiveInitialization(html, "https://example.test/", async (_, preview, token) =>
                {
                    preview();
                    await finishInitialization.Task.WaitAsync(token);
                });

                Assert.InRange(await previewHeight.Task.WaitAsync(timeout.Token), 100, 300);
                Assert.False(fullHeight.Task.IsCompleted);
                finishInitialization.SetResult();
                Assert.Equal(2600d, await fullHeight.Task.WaitAsync(timeout.Token));
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task PreparedDocument_UsesTheRequestedViewport_UntilTheHostReplacesIt()
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 800, ViewPortHeight = 400, FontSize = 16 };
        using var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(
            "<style>body{margin:0} div{height:100px} @media(min-width:700px){div{height:600px}}</style><div>Text</div>"));
        var prepared = HtmlControl.PrepareDocument(document, device);
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var heights = await session.Dispatch(() =>
        {
            var renderer = new AvaloniaHtmlRenderer { Document = prepared };
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                window.UpdateLayout();
                var preparedHeight = renderer.Height;
                renderer.RefreshDocument();
                return (preparedHeight, renderer.Height);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);

        Assert.InRange(heights.preparedHeight, 599, 601);
        Assert.InRange(heights.Height, 99, 101);
    }

    [Theory]
    [InlineData("", true)]
    // an appended element styles the one before it differently: the page is laid out anew
    [InlineData("div:last-child { color: red }", false)]
    public async Task PreparedDocument_PreparesAppendedBlocksOnTheirOwn(string css, bool isUpdated)
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 300, FontSize = 16 };
        using var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(
            $"<style>body{{margin:0}} div{{height:100px}} {css}</style><div>one</div>"));
        context.GetDomHarness().IsTextSelectionEnabled = true;
        _ = document.DocumentElement!.GetScrollWidth();
        Assert.NotNull(HtmlControl.PrepareDocument(document, device));

        document.Body!.AppendChild(document.CreateElement("div")).TextContent = "two";
        var updated = HtmlControl.TryPrepareUpdatedDocument(document, device);

        Assert.Equal(isUpdated, updated is not null);
        // else laid out anew when the page is read
        Assert.Equal(200, document.Body.GetBoundingClientRect().Height);
    }

    private static string Page(int height) =>
        $"<html><body style='margin: 0'><div style='height: {height}px'></div></body></html>";

    private sealed class HeadlessTestApplication : Application
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<HeadlessTestApplication>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false
                });
    }
}

