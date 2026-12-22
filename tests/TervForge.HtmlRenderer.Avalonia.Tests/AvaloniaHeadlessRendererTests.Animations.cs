using TervForge.HtmlRenderer.HtmlParser.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    // nothing but the control moves the clock of the animations on: they run in the window, and
    // the parts of the page painted again as they run leave the page as a full paint shows it
    [Fact]
    public async Task CssAnimationsRunInTheWindowAndLeaveThePageAsAFullPaintShowsIt()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var html = """
                <style>
                  @keyframes move { to { transform: translateX(150px) rotate(45deg) } }
                  @keyframes color { from { background-color: rgb(255, 0, 0) } to { background-color: rgb(0, 0, 255) } }
                  body { margin: 0 }
                  #box { width: 40px; height: 40px; margin: 20px; background: rgb(0, 150, 0); box-shadow: 4px 4px 6px black; animation: move 400ms linear forwards }
                  #color { width: 60px; height: 30px; animation: color 300ms linear forwards }
                </style>
                <body><div id="box"></div><div id="color"></div><p>Text below</p></body>
                """;
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 320, Height = 200, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? document = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml(html, "https://example.test/", (dom, _) => document = dom);
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                var harness = document!.Context.GetDomHarness();
                var frames = 0;
                renderer.PageLayoutUpdated += (_, _) => frames++;

                // the clock stops with the last animation, at its end
                var started = DateTime.UtcNow;
                while (harness.CurrentTime < TimeSpan.FromMilliseconds(400) && DateTime.UtcNow - started < TimeSpan.FromSeconds(5))
                {
                    await Task.Delay(15, timeout.Token);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                }

                Assert.True(harness.CurrentTime >= TimeSpan.FromMilliseconds(400));
                Assert.True(frames > 2);
                var animated = Capture(window);
                Assert.Equal(Colors.Blue, Sample(animated, renderer.TranslatePoint(new Point(30, 95), window)!.Value));

                renderer.InvalidateVisual();
                var repainted = Capture(window);
                Assert.Equal(repainted, animated);
            }
            finally
            {
                window.Close();
            }
            return 0;
        }, timeout.Token);
    }

    // a page nobody sees moves nothing: its animations go on once it is shown again
    [Fact]
    public async Task CssAnimationsOfAHiddenControlWaitUntilItIsShown()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var html = "<style>@keyframes spin { to { transform: rotate(360deg) } } #spinner { width: 30px; height: 30px; border-top: 3px solid blue; animation: spin 1s linear infinite }</style><div id=spinner></div>";
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 320, Height = 200, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            IDocument? document = null;
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml(html, "https://example.test/", (dom, _) => document = dom);
                await ready.Task.WaitAsync(timeout.Token);
                var harness = document!.Context.GetDomHarness();
                await WaitAsync(() => harness.CurrentTime > TimeSpan.Zero);

                renderer.IsVisible = false;
                await Pump(TimeSpan.FromMilliseconds(100));
                var hidden = harness.CurrentTime;
                await Pump(TimeSpan.FromMilliseconds(700));
                Assert.Equal(hidden, harness.CurrentTime);

                renderer.IsVisible = true;
                await WaitAsync(() => harness.CurrentTime > hidden);
                Assert.True(harness.CurrentTime > hidden);
            }
            finally
            {
                window.Close();
            }
            return 0;

            async Task WaitAsync(Func<bool> condition)
            {
                var started = DateTime.UtcNow;
                while (!condition() && DateTime.UtcNow - started < TimeSpan.FromSeconds(5))
                    await Pump(TimeSpan.FromMilliseconds(20));
            }

            async Task Pump(TimeSpan time)
            {
                var started = DateTime.UtcNow;
                do
                {
                    await Task.Delay(10, timeout.Token);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                }
                while (DateTime.UtcNow - started < time);
            }
        }, timeout.Token);
    }

    private static byte[] Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        using var pixels = new global::Avalonia.Media.Imaging.WriteableBitmap(frame.PixelSize, frame.Dpi, global::Avalonia.Platform.PixelFormats.Rgba8888, global::Avalonia.Platform.AlphaFormat.Premul);
        using var buffer = pixels.Lock();
        frame.CopyPixels(new PixelRect(0, 0, frame.PixelSize.Width, frame.PixelSize.Height), buffer.Address, buffer.RowBytes * buffer.Size.Height, buffer.RowBytes);
        var bytes = new byte[buffer.RowBytes * buffer.Size.Height + 8];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address, bytes, 8, bytes.Length - 8);
        BitConverter.GetBytes(buffer.RowBytes).CopyTo(bytes, 0);
        return bytes;
    }

    private static Color Sample(byte[] capture, Point at)
    {
        var rowBytes = BitConverter.ToInt32(capture, 0);
        var offset = 8 + ((int)at.Y * rowBytes) + ((int)at.X * 4);
        return Color.FromArgb(capture[offset + 3], capture[offset], capture[offset + 1], capture[offset + 2]);
    }
}
