using System.Net;
using System.Text;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Xunit;

namespace TervForge.HtmlRenderer.Avalonia.Tests;

public sealed partial class AvaloniaHeadlessRendererTests
{
    [Theory]
    [InlineData(0.5, null, null, null, "50")]
    [InlineData(1, "0", "1", "0.1", "1")]
    [InlineData(0.31, "0", "1", "0.1", "0.3")]
    [InlineData(1, "0", "10", "4", "8")]
    [InlineData(0.25, "-10", "10", null, "-5")]
    [InlineData(0.125, "0", "1", "any", "0.125")]
    [InlineData(0.5, "7", "3", null, "7")]
    public void SliderValue_StaysOnAStepInTheRange(double fraction, string? min, string? max, string? step, string expected) =>
        Assert.Equal(expected, AvaloniaHtmlRenderer.SliderValue((decimal)fraction, min, max, step));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    // the page lets the press through only after the release
    [InlineData(false, true)]
    public async Task Slider_FollowsThePointer(bool cancel, bool later)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer();
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            renderer.DocumentRendered += (_, _) => ready.TrySetResult();
            var events = new List<string>();
            Action<bool>? answer = null;
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Type == "mousedown")
                {
                    args.Handled = cancel;
                    args.IsDeferred = later;
                    answer = args.Completed;
                }
                else if (args.Type is "input" or "change")
                {
                    events.Add($"{args.Type}:{((IHtmlInputElement)args.Element).Value}");
                }
            };
            window.Show();
            try
            {
                renderer.LoadHtml("<style>body{margin:0} input{display:block;width:200px;margin:0}</style><input type='range' value='10'><p>text</p>", "https://example.test/");
                await ready.Task.WaitAsync(timeout.Token);
                window.UpdateLayout();
                Point At(double x) => renderer.TranslatePoint(new Point(x, 8), window)!.Value;

                window.MouseDown(At(100), MouseButton.Left, RawInputModifiers.None);
                window.MouseMove(At(150), RawInputModifiers.LeftMouseButton);
                // further moves past its end leave it there
                window.MouseMove(At(300), RawInputModifiers.LeftMouseButton);
                window.MouseMove(At(60), RawInputModifiers.LeftMouseButton);
                window.MouseUp(At(60), MouseButton.Left, RawInputModifiers.None);
                if (later)
                    answer!(true);
                window.MouseMove(At(20), RawInputModifiers.None);

                Assert.Equal(cancel ? [] : later ? ["input:30", "change:30"]
                    : ["input:50", "input:75", "input:100", "input:30", "change:30"], events);
                Assert.Equal("", renderer.SelectedText);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, true, false, true)]
    public async Task Checkbox_Activation_UpdatesStateAndHonorsCancellation(bool viaLabel, bool cancel, bool disabled, bool viaSpace)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var events = new List<(string Type, bool Checked)>();
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Completed is null && args.Element is IHtmlInputElement input)
                {
                    events.Add((args.Type, input.IsChecked));
                    if (args.Type == "click" && cancel)
                        args.Handled = true;
                }
            };
            window.Show();
            try
            {
                renderer.LoadHtml($$"""
                    <style>body{margin:0}input,label{position:absolute;top:5px;width:40px;height:30px;margin:0}
                    label{left:60px}</style>
                    <input type="checkbox" id="done" {{(disabled ? "disabled" : "")}}><label for="done">Done</label>
                    """, "https://example.test/");
                while (renderer.InspectionRoot is null)
                    await Task.Delay(10, timeout.Token);
                window.UpdateLayout();
                var checkbox = Assert.IsAssignableFrom<IHtmlInputElement>(renderer.InspectionRoot.QuerySelector("#done"));
                checkbox.IsIndeterminate = true;

                if (viaSpace)
                {
                    Assert.True(renderer.Focus());
                    checkbox.DoFocus();
                    window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                    Assert.False(checkbox.IsChecked);
                    window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
                }
                else
                {
                    Click(window, renderer, new Point(viaLabel ? 75 : 18, 15));
                }

                Assert.Equal(!cancel && !disabled, checkbox.IsChecked);
                Assert.Equal(cancel || disabled, checkbox.IsIndeterminate);
                (string, bool)[] activation = disabled ? [] : cancel ? [("click", true)] : [("click", true), ("input", true), ("change", true)];
                Assert.Equal(viaSpace ? [("keydown", false), ("keyup", false), ..activation] : activation, events);
                return 0;
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Radio_Click_ChangesOnlyItsGroupAndRestoresSelectionOnCancellation(bool cancel)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            var events = new List<string>();
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Completed is null && args.Element is IHtmlInputElement input)
                {
                    events.Add($"{args.Type}:{input.Id}:{input.IsChecked}");
                    args.Handled = cancel && args.Type == "click";
                }
            };
            window.Show();
            try
            {
                renderer.LoadHtml("""
                    <style>body{margin:0}input{position:absolute;top:5px;width:32px;height:30px;margin:0}</style>
                    <form><input id="first" type="radio" name="option" checked>
                    <input id="second" type="radio" name="option" style="left:50px"></form>
                    <form><input id="other" type="radio" name="option" style="left:100px" checked></form>
                    """, "https://example.test/");
                while (renderer.InspectionRoot is null)
                    await Task.Delay(10, timeout.Token);
                window.UpdateLayout();
                var root = renderer.InspectionRoot;
                var first = Assert.IsAssignableFrom<IHtmlInputElement>(root.QuerySelector("#first"));
                var second = Assert.IsAssignableFrom<IHtmlInputElement>(root.QuerySelector("#second"));
                var other = Assert.IsAssignableFrom<IHtmlInputElement>(root.QuerySelector("#other"));

                Click(window, renderer, new Point(65, 15));

                Assert.Equal(cancel, first.IsChecked);
                Assert.Equal(!cancel, second.IsChecked);
                Assert.True(other.IsChecked);
                Assert.Equal(cancel ? ["click:second:True"] : ["click:second:True", "input:second:True", "change:second:True"], events);
                if (!cancel)
                {
                    events.Clear();
                    Click(window, renderer, new Point(65, 15));
                    Assert.Equal(["click:second:True"], events);
                }
                return 0;
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);
    }

    [Fact]
    public async Task BrowserInput_ReportsEditedValueAndAllowsHostToCancelSubmission()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            string? editedValue = null;
            var submissionAttempted = false;
            var submitted = false;
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Type == "input" && args.Element is IHtmlInputElement input)
                    editedValue = input.Value;
                if (args.Type == "submit")
                {
                    submissionAttempted = true;
                    args.Handled = true;
                }
            };
            renderer.FormSubmitted += (_, _) => submitted = true;
            window.Show();
            try
            {
                renderer.LoadHtml("""
                    <style>body{margin:0;height:160px}input{width:150px;height:35px}</style>
                    <form action="/submit"><input name="name"><button>Submit</button></form>
                    """, "https://example.test/");
                while (double.IsNaN(renderer.Height))
                    await Task.Delay(10, timeout.Token);

                window.UpdateLayout();
                Click(window, renderer, new Point(30, 18));
                window.KeyTextInput("menu");
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

                Assert.Equal("menu", editedValue);
                Assert.True(submissionAttempted);
                Assert.False(submitted);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Submit_TextInputAndSubmitter_EncodeFieldsForTheSelectedMethod(bool useEnter, bool usePost)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));

        var formSubmission = await session.Dispatch<HtmlFormSubmittedEventArgs?>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var window = new Window { Width = 500, Height = 300, Content = new ScrollViewer { Content = renderer } };
            HtmlFormSubmittedEventArgs? submitted = null;
            renderer.FormSubmitted += (_, args) => submitted = args;
            window.Show();
            try
            {
                renderer.LoadHtml($$"""
                    <!doctype html>
                    <base href="/tools/">
                    <style>
                      body { margin: 0; height: 160px; }
                      input[type=search], button { position: absolute; top: 15px; height: 36px }
                      input[type=search] { left: 20px; width: 150px }
                      button { left: 200px; width: 90px }
                    </style>
                    <form method="{{(usePost ? "post" : "get")}}" action="results?old=1">
                      <input type="search" name="q" value="initial">
                      <input type="hidden" name="lang" value="ru">
                      <input type="hidden" name="omit" disabled value="bad">
                      <button name="action" value="find">Search</button>
                    </form>
                    """, "https://example.test/home");
                while (double.IsNaN(renderer.Height))
                    await Task.Delay(20, timeout.Token);

                window.UpdateLayout();
                Click(window, renderer, new Point(45, 30));
                window.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
                window.KeyReleaseQwerty(PhysicalKey.A, RawInputModifiers.Control);
                window.KeyTextInput("привет & x🙂");
                window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
                if (useEnter)
                    window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                else
                    Click(window, renderer, new Point(230, 30));

                return submitted;
            }
            finally
            {
                window.Close();
            }
        }, timeout.Token);

        Assert.NotNull(formSubmission);
        Assert.Equal("https://example.test/tools/results", formSubmission.Address.GetLeftPart(UriPartial.Path));
        if (usePost)
        {
            Assert.Equal("?old=1", formSubmission.Address.Query);
            Assert.NotNull(formSubmission.PostBody);
            Assert.Equal("q=привет & x&lang=ru&action=find",
                WebUtility.UrlDecode(Encoding.ASCII.GetString(formSubmission.PostBody.Value.Span)));
        }
        else
        {
            Assert.Null(formSubmission.PostBody);
            Assert.Equal("?q=привет & x&lang=ru&action=find", WebUtility.UrlDecode(formSubmission.Address.Query));
        }
    }

    [Fact]
    public async Task ClickAndTyping_TellTheClientPointAndTheEdit()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessTestApplication));
        await session.Dispatch<int>(async () =>
        {
            var renderer = new AvaloniaHtmlRenderer { Focusable = true };
            var viewer = new ScrollViewer { Content = renderer };
            var window = new Window { Width = 500, Height = 300, Content = viewer };
            var events = new List<string>();
            renderer.DocumentEvent += (_, args) =>
            {
                if (args.Type == "click")
                    events.Add($"click:{args.Element.Id}:{args.ClientPoint}");
                if (args.Type == "input")
                    events.Add($"input:{args.TextInput?.InputType}:{args.TextInput?.Data ?? "null"}");
            };
            window.Show();
            try
            {
                renderer.LoadHtml("""
                    <style>body{margin:0;height:1000px}input{position:absolute;top:400px;left:20px;width:150px;height:30px}</style>
                    <input id="field">
                    """, "https://example.test/");
                while (double.IsNaN(renderer.Height))
                    await Task.Delay(10, timeout.Token);
                window.UpdateLayout();
                viewer.Offset = new Vector(0, 350);
                window.UpdateLayout();

                Click(window, renderer, new Point(30, 410));
                window.KeyTextInput("ab");
                window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);

                Assert.Equal(["click:field:30, 60", "input:insertText:ab", "input:deleteContentBackward:null"], events);
            }
            finally
            {
                window.Close();
            }

            return 0;
        }, timeout.Token);
    }

    private static void Click(Window window, AvaloniaHtmlRenderer renderer, Point location)
    {
        var point = renderer.TranslatePoint(location, window)!.Value;
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
    }
}
