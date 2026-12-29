using System.Net;
using System.Text;
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Io;
using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;
using TervForge.HtmlRenderer.Skia;

namespace TervForge.HtmlRenderer.Tests;

/// <summary>
/// Responsive image source selection: `srcset`, `sizes` and `&lt;picture&gt;` (`HtmlRenderer`'s
/// <c>ResponsiveImageSourceSelector</c>). Each candidate is a data-URI SVG of its own natural size,
/// so the drawn image says which resource was selected: an SVG is drawn at its natural size when
/// no width/height is authored, making <see cref="RenderedImage.Width"/> the candidate's size.
/// </summary>
public sealed class ResponsiveImageSelectionTests
{
    [Theory]
    [InlineData(1d, 10)]
    [InlineData(2d, 30)]
    public async Task DensitySrcsetPicksTheSmallestCandidateCoveringTheDevicePixelRatio(double devicePixelRatio, int expectedSize)
    {
        var oneX = SvgDataUri(10, 10, "#ff0000");
        var twoX = SvgDataUri(30, 30, "#00ff00");
        var src = SvgDataUri(20, 20, "#0000ff");
        var document = await ParseAsync($"""
            <html><body><img alt="" src="{src}" srcset="{oneX} 1x, {twoX} 2x"></body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400, devicePixelRatio));

        // The 20x20 `src` is the fallback only: it is never drawn, at either density.
        Assert.Equal(expectedSize, image.Image.Width);
        Assert.Equal(expectedSize, image.Image.Height);
    }

    [Theory]
    [InlineData(400d, 100)]
    [InlineData(800d, 400)]
    public async Task WidthSrcsetUsesSizesEvaluatedAtTheViewport(double viewportWidth, int expectedSize)
    {
        var small = SvgDataUri(100, 50, "#ff0000");
        var large = SvgDataUri(400, 50, "#00ff00");
        var document = await ParseAsync($"""
            <html><body>
              <img alt="" sizes="(min-width: 500px) 400px, 100px" srcset="{small} 100w, {large} 400w">
            </body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth));

        Assert.Equal(expectedSize, image.Image.Width);
        Assert.Equal(50, image.Image.Height);
    }

    [Fact]
    public async Task SizesWithoutADefaultFallsBackToOneHundredViewportWidths()
    {
        var small = SvgDataUri(100, 50, "#ff0000");
        var medium = SvgDataUri(400, 50, "#00ff00");
        var large = SvgDataUri(800, 50, "#0000ff");
        var document = await ParseAsync($"""
            <html><body>
              <img alt="" sizes="(min-width: 500px) 400px" srcset="{small} 100w, {medium} 400w, {large} 800w">
            </body></html>
            """);

        // The only entry does not match at 400px, so the source size is 100vw = 400px.
        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400));

        Assert.Equal(400, image.Image.Width);
    }

    [Theory]
    [InlineData(800d, 40)]
    [InlineData(400d, 20)]
    public async Task PictureSourceOverridesTheImageFallbackOnlyWhenItsMediaMatches(double viewportWidth, int expectedSize)
    {
        var skipped = SvgDataUri(50, 50, "#ffff00");
        var matching = SvgDataUri(40, 40, "#ff0000");
        var fallback = SvgDataUri(20, 20, "#0000ff");
        var document = await ParseAsync($"""
            <html><body>
              <picture>
                <source type="text/plain" srcset="{skipped} 1x">
                <source media="(min-width: 500px)" srcset="{matching} 1x">
                <img alt="" src="{fallback}">
              </picture>
            </body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth));

        Assert.Equal(expectedSize, image.Image.Width);
    }

    [Fact]
    public async Task FirstMatchingPictureSourceWins()
    {
        var first = SvgDataUri(40, 40, "#ff0000");
        var second = SvgDataUri(60, 60, "#00ff00");
        var document = await ParseAsync($"""
            <html><body>
              <picture>
                <source srcset="{first} 1x">
                <source srcset="{second} 1x">
                <img alt="" src="{second}">
              </picture>
            </body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400));

        Assert.Equal(40, image.Image.Width);
    }

    [Fact]
    public async Task PictureFallsBackToTheImageSrcsetWhenNoSourceMatches()
    {
        var oneX = SvgDataUri(10, 10, "#ff0000");
        var twoX = SvgDataUri(30, 30, "#00ff00");
        var fallback = SvgDataUri(20, 20, "#0000ff");
        var document = await ParseAsync($"""
            <html><body>
              <picture>
                <source media="(min-width: 500px)" srcset="{twoX} 1x">
                <img alt="" src="{fallback}" srcset="{oneX} 1x, {twoX} 2x">
              </picture>
            </body></html>
            """);

        // The only source does not match at 400px, so the <img>'s own srcset applies (and its 2x
        // candidate wins at DPR 2), not its `src`.
        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400, devicePixelRatio: 2d));

        Assert.Equal(30, image.Image.Width);
    }

    [Fact]
    public async Task PictureSourceUsesItsOwnSizesAttribute()
    {
        var small = SvgDataUri(100, 50, "#ff0000");
        var large = SvgDataUri(300, 50, "#00ff00");
        var fallback = SvgDataUri(20, 20, "#0000ff");
        var document = await ParseAsync($"""
            <html><body>
              <picture>
                <source sizes="300px" srcset="{small} 100w, {large} 300w">
                <img alt="" sizes="100px" src="{fallback}">
              </picture>
            </body></html>
            """);

        // The source's own 300px wins over the <img>'s 100px, so the 300w candidate is selected.
        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400));

        Assert.Equal(300, image.Image.Width);
    }

    [Fact]
    public async Task EmptySrcsetFallsBackToTheImageSource()
    {
        var fallback = SvgDataUri(20, 20, "#0000ff");
        var document = await ParseAsync($"""
            <html><body><img alt="" src="{fallback}" srcset=""></body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400));

        Assert.Equal(20, image.Image.Width);
    }

    [Fact]
    public async Task MalformedDescriptorSkipsOnlyItsOwnCandidate()
    {
        var malformed = SvgDataUri(40, 40, "#ff0000");
        var valid = SvgDataUri(10, 10, "#00ff00");
        var document = await ParseAsync($"""
            <html><body><img alt="" srcset="{malformed} 2q, {valid} 1x"></body></html>
            """);

        var image = SingleDrawnImage(document, CreateDevice(viewportWidth: 400));

        Assert.Equal(10, image.Image.Width);
    }

    [Fact]
    public async Task SrcsetCandidateIsLoadedFromItsOwnUrlNotFromTheImageSource()
    {
        var small = Png(10, 10, SKColors.Red);
        var large = Png(30, 30, SKColors.Green);
        var configuration = Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(CreateDevice(400))
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true })
            .With(new PngUrlRequester(new Dictionary<string, byte[]>
            {
                ["http://localhost/small.png"] = small,
                ["http://localhost/large.png"] = large,
            }));

        var context = BrowsingContext.New(configuration);
        var document = await context.OpenAsync(request => request.Content("""
            <html><body>
              <img alt="" src="http://localhost/small.png" srcset="http://localhost/small.png 1x, http://localhost/large.png 2x">
            </body></html>
            """));
        await document.WaitForReadyAsync();

        // The `<img>`'s own download is the 10x10 `src`; the selected 30x30 candidate has no
        // download of its own and must be fetched by its URL instead.
        var image = SingleDrawnImage(document, CreateDevice(400, devicePixelRatio: 2d));

        Assert.Equal(30, image.Image.Width);
    }

    [Fact]
    public async Task SrcsetCandidateTheImageAlreadyDownloads_IsNotFetchedAgain()
    {
        var requester = new PngUrlRequester(new Dictionary<string, byte[]>
        {
            ["http://localhost/small.png"] = Png(10, 10, SKColors.Red),
            ["http://localhost/large.png"] = Png(30, 30, SKColors.Green),
        });
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(CreateDevice(400))
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true })
            .With(requester));
        var document = await context.OpenAsync(request => request.Content("""
            <html><body><img alt="" src="http://localhost/small.png" srcset="http://localhost/large.png 2x"></body></html>
            """));
        await document.WaitForReadyAsync();
        var element = (TervForge.HtmlRenderer.HtmlParser.Html.Dom.IHtmlImageElement)document.QuerySelector("img")!;
        await TervForge.HtmlRenderer.HtmlParser.Html.Dom.ImageExtensions.LoadAsync(element, new Url("http://localhost/large.png"), 2d);

        var image = SingleDrawnImage(document, CreateDevice(400, devicePixelRatio: 2d));

        Assert.Equal(30, image.Image.Width);
        Assert.Equal(1, requester.Requests["http://localhost/large.png"]);
    }

    [Fact]
    public async Task SkipsPendingImageDownloads_ImageStillDownloading_IsLeftOutThenDrawnOnceLoaded()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requester = new PngUrlRequester(new Dictionary<string, byte[]>
        {
            ["http://localhost/held.png"] = Png(10, 10, SKColors.Red),
        }, release.Task);
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(CreateDevice(400))
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true })
            .With(requester));
        var document = await context.OpenAsync(request => request.Content("""
            <html><body><div style="width:20px;height:20px;background-image:url(http://localhost/held.png)"></div></body></html>
            """));

        HtmlRenderer.SetSkipsPendingImageDownloads(document, true);
        var preview = new HtmlRenderer().BuildDisplayList(document, CreateDevice(400));
        HtmlRenderer.SetSkipsPendingImageDownloads(document, false);
        release.SetResult();
        var loaded = new HtmlRenderer().BuildDisplayList(document, CreateDevice(400));

        Assert.DoesNotContain(preview.Commands, command => command is FillRectCommand { Paint: RenderImagePaint });
        Assert.Contains(loaded.Commands, command => command is FillRectCommand { Paint: RenderImagePaint });
        Assert.Equal(1, requester.Requests["http://localhost/held.png"]);
    }

    [Fact]
    public async Task SkipPendingImageDownloads_ImageAddedByScript_IsNotWaitedForAndLaidOutOnceItArrives()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requester = new PngUrlRequester(new Dictionary<string, byte[]>
        {
            ["http://localhost/held.png"] = Png(10, 20, SKColors.Red),
        }, release.Task);
        var context = BrowsingContext.New(Configuration.Default
            .WithCss()
            .WithRendering()
            .WithRenderDevice(CreateDevice(400))
            .WithDefaultLoader(new LoaderOptions { IsResourceLoadingEnabled = true })
            .With(requester));
        var document = await context.OpenAsync(request => request.Content("""
            <html><body style="margin:0"><div><img id="image" style="display:block"></div><p id="after">After</p></body></html>
            """));
        var arrived = new TaskCompletionSource<IElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        HtmlRenderer.SkipPendingImageDownloads(document, arrived.SetResult);
        var state = (InteractiveHtmlRendererState)context.GetDomHarness();
        var image = document.GetElementById("image")!;
        _ = image.GetBoundingClientRect();

        image.SetAttribute("src", "http://localhost/held.png");
        var before = image.GetBoundingClientRect().Height;
        release.SetResult();
        state.NotifyImageArrived(await arrived.Task.WaitAsync(TimeSpan.FromSeconds(20)));

        Assert.NotEqual(20, before);
        Assert.Same(image, await arrived.Task);
        Assert.Equal(20, image.GetBoundingClientRect().Height);
        Assert.Equal(1, requester.Requests["http://localhost/held.png"]);
    }

    private static DrawImageCommand SingleDrawnImage(IDocument document, DefaultRenderDevice device)
    {
        var displayList = new HtmlRenderer().BuildDisplayList(document, device);

        return Assert.Single(displayList.Commands.OfType<DrawImageCommand>());
    }

    private static DefaultRenderDevice CreateDevice(double viewportWidth, double devicePixelRatio = 1d) => new()
    {
        ViewPortWidth = (int)viewportWidth,
        ViewPortHeight = 300,
        DeviceWidth = (int)Math.Round(viewportWidth * devicePixelRatio),
        DeviceHeight = (int)Math.Round(300 * devicePixelRatio),
        FontSize = 16f,
    };

    /// <summary>
    /// A data-URI SVG of the given natural size. Base64 keeps the URI free of white space and of
    /// any comma other than the one separating the media type from the payload.
    /// </summary>
    private static string SvgDataUri(int width, int height, string color)
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='{height}'>" +
                  $"<rect width='{width}' height='{height}' fill='{color}'/></svg>";

        return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }

    private static byte[] Png(int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>
    /// Serves a fixed PNG payload per requested URL, so a test can tell which URL was fetched.
    /// </summary>
    private sealed class PngUrlRequester(Dictionary<string, byte[]> images, Task? held = null) : BaseRequester
    {
        public System.Collections.Concurrent.ConcurrentDictionary<string, int> Requests { get; } = new();

        public override bool SupportsProtocol(string protocol) =>
            string.Equals(protocol, "http", StringComparison.OrdinalIgnoreCase);

        protected override async Task<IResponse?> PerformRequestAsync(Request request, CancellationToken cancel)
        {
            Requests.AddOrUpdate(request.Address.Href, 1, (_, count) => count + 1);
            if (held is not null)
            {
                await held.WaitAsync(cancel);
            }

            if (!images.TryGetValue(request.Address.Href, out var png))
            {
                return null;
            }

            return new DefaultResponse
            {
                Address = request.Address,
                StatusCode = HttpStatusCode.OK,
                Headers = new Dictionary<string, string> { ["Content-Type"] = "image/png" },
                Content = new MemoryStream(png),
            };
        }
    }

    private static async Task<IDocument> ParseAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default.WithCss());
        var document = await context.OpenAsync(request => request.Content(html));

        // Keep the expectations in viewport coordinates, without the UA sheet's body margin.
        var resetStyle = document.CreateElement("style");
        resetStyle.TextContent = "html, body { margin: 0 }";
        document.Head?.Prepend(resetStyle);

        return document;
    }
}
