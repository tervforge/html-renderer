using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Theory]
    [InlineData(100.25)]
    [InlineData(100.5)]
    [InlineData(100.75)]
    [InlineData(101.5)]
    public async Task StickyHeader_StaysOnWholePixels_WhenThePageIsScrolledByAFraction(double offset)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var viewer = new ScrollViewer
            {
                Content = renderer,
                // a page scroll viewer as a theme templates it
                Template = new FuncControlTemplate<ScrollViewer>((scrollViewer, scope) => new ScrollContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [~ContentPresenter.ContentProperty] = scrollViewer[~ContentControl.ContentProperty],
                }.RegisterInNameScope(scope)),
            };
            viewer.SizeChanged += (_, e) => renderer.MinHeight = e.NewSize.Height;
            var window = new Window { Width = 300, Height = 200, Content = viewer };
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml(
                    """
                    <body style="margin:0;background:rgb(255,255,255)">
                      <div style="position:sticky;top:0;height:40px;background:rgb(0,0,255)">
                        <div style="position:absolute;top:10px;left:50px;width:20px;height:20px;background:red"></div>
                      </div>
                      <div style="height:2000px"></div>
                      <div style="position:absolute;top:150px;left:100px;width:20px;height:20px;background:lime"></div>
                      <div style="position:fixed;top:45px;left:150px">
                        <div style="position:absolute;top:5px;left:0;width:20px;height:20px;background:magenta"></div>
                      </div>
                    </body>
                    """,
                    "https://example.test/");
                await rendered.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                using (var initial = window.CaptureRenderedFrame()!)
                {
                    Assert.Equal((255, 0, 255), PixelAt(initial, 155, 56));
                }

                viewer.Offset = new Vector(0, offset);
                window.UpdateLayout();
                await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
                using var frame = window.CaptureRenderedFrame()!;

                // the scroll viewer places the page on whole pixels, so the header is held there
                // too, not by the fraction it differs from the offset (its edges would blur and move)
                Assert.Equal(offset, viewer.Offset.Y);
                Assert.Equal((0, 0, 255), PixelAt(frame, 10, 0));
                Assert.Equal((0, 0, 255), PixelAt(frame, 10, 39));
                Assert.Equal((255, 255, 255), PixelAt(frame, 10, 40));
                Assert.Equal((255, 0, 0), PixelAt(frame, 55, 15));
                Assert.Equal((0, 255, 0), PixelAt(frame, 105, 55));
                Assert.Equal((255, 0, 255), PixelAt(frame, 155, 56));
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    [Fact]
    public async Task StickyHeader_MovesInTheSameFrameAsThePage()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var viewer = new ScrollViewer
            {
                Content = renderer,
                Template = new FuncControlTemplate<ScrollViewer>((scrollViewer, scope) => new ScrollContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    [~ContentPresenter.ContentProperty] = scrollViewer[~ContentControl.ContentProperty],
                }.RegisterInNameScope(scope)),
            };
            var window = new Window { Width = 300, Height = 200, Content = viewer };
            var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => rendered.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml(
                    """
                    <body style="margin:0;background:rgb(255,255,255)">
                      <div style="position:sticky;top:0;height:40px;background:rgb(0,0,255)"></div>
                      <div style="height:2000px"></div>
                    </body>
                    """,
                    "https://example.test/");
                await rendered.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                window.CaptureRenderedFrame()?.Dispose();

                for (var offset = 50; offset <= 250; offset += 50)
                {
                    viewer.Offset = new Vector(0, offset);
                    // one frame only: a later one would hide a header that trails the page
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    using var frame = window.GetLastRenderedFrame()!;
                    Assert.Equal((0, 0, 255), PixelAt(frame, 10, 0));
                    Assert.Equal((0, 0, 255), PixelAt(frame, 10, 39));
                    Assert.Equal((255, 255, 255), PixelAt(frame, 10, 40));
                }
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    private static (int R, int G, int B) PixelAt(WriteableBitmap bitmap, int x, int y)
    {
        using var buffer = bitmap.Lock();
        var pixel = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address + (y * buffer.RowBytes) + (x * 4), pixel, 0, 4);
        // BGRA or RGBA: blue and red are told apart by the format
        return buffer.Format == global::Avalonia.Platform.PixelFormat.Bgra8888 ? (pixel[2], pixel[1], pixel[0]) : (pixel[0], pixel[1], pixel[2]);
    }
}
