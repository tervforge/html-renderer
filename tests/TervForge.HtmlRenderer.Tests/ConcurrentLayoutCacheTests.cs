namespace TervForge.HtmlRenderer.Tests;

using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// The caches the layouts share (the gradients of background layers and the faces of
/// <c>@font-face</c> rules, both kept across documents) and those a document keeps between its
/// layouts (the style maps and render tree an earlier layout created, the text styles resolved
/// from a style map) give the same frames when documents are laid out on several threads at once
/// as when one document is laid out alone.
/// </summary>
public sealed class ConcurrentLayoutCacheTests
{
    private const int Threads = 8;
    private const int Steps = 6;

    private static readonly string Page = BuildPage();

    [Fact]
    public async Task DocumentsLaidOutAtOnceGetTheFramesOfOneLaidOutAlone()
    {
        var expected = await RunStepsAsync();

        using var start = new Barrier(Threads);
        var runs = Enumerable.Range(0, Threads)
            .Select(_ => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return RunStepsAsync().GetAwaiter().GetResult();
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))
            .ToArray();

        foreach (var frames in await Task.WhenAll(runs))
        {
            Assert.Equal(expected.Count, frames.Count);

            for (var step = 0; step < expected.Count; step++)
            {
                Assert.True(expected[step] == frames[step], $"Frame {step} differs from the one laid out alone.");
            }
        }
    }

    [Fact]
    public async Task TheFacesOfOneDocumentAskedForAtOnceAreTheSame()
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 400, ViewPortHeight = 300, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content($"<html><head><style>{FontRules}</style></head><body></body></html>"));
        var expected = FontFaceLoader.LoadCss(document);

        var faces = new IReadOnlyList<Rendering.FontFace>[Threads * 4];
        Parallel.For(0, faces.Length, new ParallelOptions { MaxDegreeOfParallelism = Threads }, i => faces[i] = FontFaceLoader.LoadCss(document));

        foreach (var loaded in faces)
        {
            Assert.Equal(expected.Count, loaded.Count);

            for (var i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].Family, loaded[i].Family);
                Assert.Equal(expected[i].Weight, loaded[i].Weight);
                Assert.Equal(expected[i].Display, loaded[i].Display);
            }
        }
    }

    private const string FontRules = """
        @font-face { font-family: First; src: local("Serif"); font-weight: 700; font-display: swap }
        @font-face { font-family: Second; src: local("Sans"), local("Serif") }
        @font-face { font-family: Third; src: local("Monospace"); font-style: italic }
        """;

    // enough elements to create the style maps on several threads, with gradients in em, web
    // fonts and text styles inherited through several levels
    private static string BuildPage()
    {
        var body = new System.Text.StringBuilder();

        for (var i = 0; i < 60; i++)
        {
            body.Append($"""
                <section class="s{i % 4}" id="s{i}">
                  <h3>Section {i}</h3>
                  <p>Text <b>bold</b> <span class="f{i % 3}">font {i}</span> <i>italic</i></p>
                  <div class="g{i % 5}">gradient</div>
                </section>
                """);
        }

        return $$"""
            <html><head><style>
            {{FontRules}}
            body { margin: 0; font: 13px sans-serif }
            .s0 { color: rgb(20, 20, 20) } .s1 { color: rgb(0, 90, 0); font-size: 15px }
            .s2 { letter-spacing: 1px } .s3 { font-size: 1.2em; line-height: 1.4 }
            .f0 { font-family: First } .f1 { font-family: Second } .f2 { font-family: Third }
            .g0 { background: linear-gradient(90deg, red 1em, blue) }
            .g1 { background: linear-gradient(to bottom, rgb(0, 0, 0) 0, rgb(255, 255, 255) 2em) }
            .g2 { background: radial-gradient(circle 3em, yellow, green) }
            .g3 { background: linear-gradient(45deg, red, blue 50%, green), linear-gradient(red 0.5em, transparent) }
            .g4 { background: repeating-linear-gradient(90deg, black 0, black 0.25em, white 0.25em, white 0.5em) }
            .on { color: rgb(200, 0, 0); padding-left: 3px; font-size: 18px }
            </style></head><body>{{body}}</body></html>
            """;
    }

    // each step changes the class or text of a few elements and lays the page out again, which
    // takes the styles of what the change does not reach
    private static async Task<List<string>> RunStepsAsync()
    {
        var device = new DefaultRenderDevice { ViewPortWidth = 600, ViewPortHeight = 400, FontSize = 16 };
        var context = BrowsingContext.New(Configuration.Default.WithCss().WithRenderDevice(device));
        var document = await context.OpenAsync(request => request.Content(Page));
        var state = (InteractiveHtmlRendererState)context.GetDomHarness();
        state.IsTextSelectionEnabled = false;

        var frames = new List<string> { Describe(state.PrepareFrame().DisplayList) };

        for (var step = 1; step < Steps; step++)
        {
            document.GetElementById($"s{step * 7 % 60}")!.ClassList.Toggle("on");
            document.GetElementById($"s{step * 11 % 60}")!.QuerySelector("b")!.TextContent = $"changed {step}";
            document.GetElementById($"s{step * 13 % 60}")!.QuerySelector("div")!.ClassName = $"g{(step + 2) % 5}";
            frames.Add(Describe(state.PrepareFrame().DisplayList));
        }

        return frames;
    }

    private static string Describe(Rendering.DisplayList list) => string.Join('\n', list.Commands.Select(command => command.ToString()));
}
