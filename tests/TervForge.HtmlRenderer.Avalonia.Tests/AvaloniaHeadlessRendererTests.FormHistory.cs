using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Xunit;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Fact]
    public async Task CaptureTextInputState_EditedFields_RestoresMatchingAllowedFields()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        var values = await session.Dispatch<string[]>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 600, Height = 300, Content = new ScrollViewer { Content = renderer } };
            window.Show();
            try
            {
                const string style = """
                    <style>body{margin:0;height:210px}input{position:absolute;left:20px;width:180px;height:26px}</style>
                    """;
                const string fields = """
                    <input style="top:12px" id="query" name="q" type="search">
                    <input style="top:52px" id="cleared" name="clear" value="default">
                    <input style="top:92px" id="off" name="off" autocomplete="off">
                    <input style="top:132px" id="code" name="code" autocomplete="one-time-code">
                    """;
                var firstFrame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                renderer.DocumentRendered += (_, _) => firstFrame.TrySetResult();
                renderer.LoadHtml(style + fields, "https://example.test/form");
                await firstFrame.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();

                Click(window, renderer, new Point(45, 25));
                window.KeyTextInput("новый & query");
                Click(window, renderer, new Point(45, 65));
                window.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
                window.KeyReleaseQwerty(PhysicalKey.A, RawInputModifiers.Control);
                window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
                Click(window, renderer, new Point(45, 105));
                window.KeyTextInput("private");
                Click(window, renderer, new Point(45, 145));
                window.KeyTextInput("123456");

                var saved = renderer.CaptureTextInputState();
                Assert.NotNull(saved);
                var restored = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                renderer.LoadHtml(style + "<input id='added' style='top:172px'>" + fields, "https://example.test/form", (document, _) =>
                {
                    saved.Restore(document);
                    restored.SetResult(new[] { "query", "cleared", "off", "code", "added" }
                        .Select(id => ((IHtmlInputElement)document.GetElementById(id)!).Value ?? "")
                        .ToArray());
                });
                return await restored.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);

        Assert.Equal(new[] { "новый & query", "", "", "", "" }, values);
    }
}
