using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    // a section as tall as the viewport, then 400px of rows
    private const string ViewportTallPage =
        "<style>body{margin:0}.hero{min-height:100vh}p{margin:0;height:20px}</style><div class=hero>Hero</div>";

    private static readonly string ViewportTallPageWithRows =
        ViewportTallPage + string.Concat(Enumerable.Repeat("<p>Row</p>", 20));

    [Fact]
    public async Task ViewportHeight_IsTheScrollViewersAfterTheRendererTookThePageHeight()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var viewer = new ScrollViewer { Content = renderer };
            // as a browser does: the page fills the viewport at least
            viewer.SizeChanged += (_, e) => renderer.MinHeight = e.NewSize.Height;
            var window = new Window { Width = 500, Height = 300, Content = viewer };
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml(ViewportTallPageWithRows, "https://example.test/");
                await rendered.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                Assert.Equal(700, renderer.Height);

                // a new layout, as after a script changed the page: 100vh is still the viewport's
                // 300px, not the 700px the renderer is tall now
                for (var refresh = 0; refresh < 3; refresh++)
                {
                    renderer.RefreshDocument();
                    await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                    window.UpdateLayout();
                    Assert.Equal(700, renderer.Height);
                }

                // the next page does not take the height of the one before as its viewport
                rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                renderer.LoadHtml(ViewportTallPage, "https://example.test/next");
                await rendered.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                Assert.Equal(300, renderer.Height);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }
}
