using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Xunit;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Fact]
    public async Task PointerOverALink_HoversItShowsAHandAndItsTitle()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var viewer = new ScrollViewer { Content = renderer };
            var window = new Window { Width = 500, Height = 300, Content = viewer };
            var events = new List<string>();
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Type.StartsWith("mouse", StringComparison.Ordinal))
                    events.Add($"{args.Type}:{args.Element.Id}");
            };
            window.Show();
            try
            {
                renderer.LoadHtml("""
                    <style>body{margin:0} a{display:block;width:200px;height:40px} a:hover{color:red} p{height:40px;margin:0}</style>
                    <div id="box" title="Box tip"><a id="link" href="/next">Next</a><p id="plain" title="">Plain</p></div>
                    """, "https://example.test/");
                while (double.IsNaN(renderer.Height))
                    await Task.Delay(10, timeout.Token);
                window.UpdateLayout();
                var link = FindElement(renderer, "link");

                Move(window, renderer, new Point(20, 20));

                Assert.True(link.Matches("a:hover"));
                Assert.Equal(StandardCursorType.Hand, CursorType(renderer));
                Assert.Equal("Box tip", ToolTip.GetTip(renderer));
                // entering from outside the page enters html and body too
                Assert.Equal(["mouseover:link", "mouseenter:", "mouseenter:", "mouseenter:box", "mouseenter:link", "mousemove:link"], events);

                events.Clear();
                Move(window, renderer, new Point(20, 60));

                Assert.False(link.Matches("a:hover"));
                Assert.Equal(StandardCursorType.Arrow, CursorType(renderer));
                // an empty title hides the one around it
                Assert.Null(ToolTip.GetTip(renderer));
                Assert.Equal(["mouseout:link", "mouseleave:link", "mouseover:plain", "mouseenter:plain", "mousemove:plain"], events);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    // as a slider is dragged, whose script cancels the press so that no text is selected
    [Theory]
    [InlineData(false, false, "Hello wide world")]
    [InlineData(true, false, "")]
    [InlineData(false, true, "Hello wide world")]
    [InlineData(true, true, "")]
    public async Task APressAndADrag_ReachThePage_WhichMayCancelTheSelection(bool cancel, bool later, string selected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 400, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var events = new List<string>();
            Action<bool>? answer = null;
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Type is not ("mousedown" or "mousemove" or "mouseup"))
                    return;

                events.Add($"{args.Type}:{args.Element.LocalName}:{args.Buttons}:{args.ClientPoint}");
                if (args.Type != "mousedown")
                    return;

                args.IsDeferred = later;
                args.Handled = cancel;
                answer = args.Completed;
            };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            window.Show();
            try
            {
                renderer.LoadHtml("<style>body{margin:0}</style><p style='margin:0'>Hello wide world</p>", "https://example.test/");
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();

                var (start, end) = (renderer.TranslatePoint(new Point(0, 8), window)!.Value, renderer.TranslatePoint(new Point(390, 8), window)!.Value);
                window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
                window.MouseMove(end, RawInputModifiers.LeftMouseButton);
                window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
                if (later)
                {
                    Assert.Equal("", renderer.SelectedText);
                    answer!(!cancel);
                }

                Assert.Equal(selected, renderer.SelectedText);
                Assert.Equal(["mousedown:p:1:0, 8", "mousemove:p:1:390, 8", "mouseup:p:0:390, 8"], events);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    private static void Move(Window window, AvaloniaHtmlRenderer renderer, Point location) =>
        window.MouseMove(renderer.TranslatePoint(location, window)!.Value, RawInputModifiers.None);

    private static StandardCursorType CursorType(AvaloniaHtmlRenderer renderer) => renderer.HoverCursorType;

    private static TervForge.HtmlRenderer.HtmlParser.Dom.IElement FindElement(AvaloniaHtmlRenderer renderer, string id) =>
        renderer.InspectionRoot!.Owner!.GetElementById(id)!;
}
