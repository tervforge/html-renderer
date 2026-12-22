using System.Globalization;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed partial class AvaloniaHtmlRenderer
{
    private IHtmlElement? _textInput;
    private IHtmlInputElement? _spacePressedInput;

    /// <summary>Occurs when the user submits a GET or URL-encoded POST form.</summary>
    public event EventHandler<HtmlFormSubmittedEventArgs>? FormSubmitted;

    /// <summary>Captures edited text fields in the currently rendered document.</summary>
    public HtmlTextInputState? CaptureTextInputState() =>
        (Document?.Dom ?? _parsedDocument) is { } document ? HtmlTextInputState.Capture(document) : null;

    private static IElement? FindFormControl(IElement? hit)
    {
        for (var element = hit; element is not null; element = element.ParentElement)
        {
            if (element is IHtmlInputElement or IHtmlButtonElement or IHtmlTextAreaElement)
                return element;
            if (element is IHtmlLabelElement { Control: IElement control })
                return control;
            if (element is IHtmlAnchorElement)
                break;
        }

        return null;
    }

    private static bool IsCheckable(IHtmlInputElement input) => input.Type is "checkbox" or "radio";

    private static bool IsSameRadioGroup(IHtmlInputElement first, IHtmlInputElement second) =>
        first.Type == "radio" && second.Type == "radio" && !string.IsNullOrEmpty(first.Name) &&
        first.Name == second.Name && ReferenceEquals(first.Form, second.Form) &&
        ReferenceEquals(first.GetRoot(), second.GetRoot());

    private void ActivateCheckableInput(IHtmlInputElement input, IDomHarness harness, Point? clientPoint = null)
    {
        if (!input.IsConnected() || input.IsDisabled())
            return;

        BlurTextInput();
        _disclosureFocus = null;
        input.DoFocus();
        if (!ReferenceEquals(_interaction, harness) || !input.IsConnected())
            return;

        var wasChecked = input.IsChecked;
        var wasIndeterminate = input.IsIndeterminate;
        var isCheckbox = input.Type == "checkbox";
        var previousRadio = !isCheckbox && !wasChecked && !string.IsNullOrEmpty(input.Name) &&
            input.GetRoot() is IParentNode root
            ? root.QuerySelectorAll("input").OfType<IHtmlInputElement>().FirstOrDefault(candidate =>
                candidate.IsChecked && IsSameRadioGroup(input, candidate))
            : null;

        // AngleSharp clears the previous radio in the group when the new one is checked.
        var didChange = isCheckbox || !wasChecked;
        if (didChange)
            input.IsChecked = !isCheckbox || !wasChecked;
        if (isCheckbox)
            input.IsIndeterminate = false;
        if (!RaiseDocumentEvent(input, "click", cancelable: true, clientPoint: clientPoint))
        {
            input.IsChecked = wasChecked;
            if (isCheckbox)
                input.IsIndeterminate = wasIndeterminate;
            if (previousRadio is not null && IsSameRadioGroup(input, previousRadio))
                previousRadio.IsChecked = true;
        }
        else if (didChange && ReferenceEquals(_interaction, harness) && input.IsConnected())
        {
            RaiseDocumentEvent(input, "input", cancelable: false);
            if (ReferenceEquals(_interaction, harness) && input.IsConnected())
                RaiseDocumentEvent(input, "change", cancelable: false);
        }

        ScheduleFormRepaint(input);
        if (previousRadio is not null)
            ScheduleFormRepaint(previousRadio);
    }

    private bool ActivateFormControl(IElement? control)
    {
        if (control is IHtmlElement input &&
            input is IHtmlInputElement { Type: "text" or "search" } or IHtmlTextAreaElement && !input.IsDisabled())
        {
            if (!input.IsFocused)
            {
                BlurTextInput();
                input.DoFocus();
            }

            _textInput = input;
            CollapseSelection(input);
            ScheduleFormRepaint(input);
            return true;
        }

        BlurTextInput();
        if (control is not IHtmlElement element || !IsSubmitButton(element))
            return false;

        var form = element is IHtmlButtonElement button ? button.Form : ((IHtmlInputElement)element).Form;
        if (form is not null && !element.IsDisabled())
            SubmitForm(form, element);
        return true;
    }

    private static bool IsSubmitButton(IHtmlElement? element) =>
        element is IHtmlInputElement { Type: "submit" or "image" } or IHtmlButtonElement { Type: "submit" };

    /// <summary>Submits a connected form in the current document using the HTMLFormElement.submit behavior.</summary>
    public void SubmitFormFromScript(IHtmlFormElement form)
    {
        if (ReferenceEquals(form.Owner, Document?.Dom ?? _parsedDocument) && form.IsConnected())
            SubmitForm(form, submitter: null, scripted: true);
    }

    private void SubmitForm(IHtmlFormElement form, IHtmlElement? submitter, bool scripted = false)
    {
        if (FormSubmitted is not { } submitted)
            return;

        var method = submitter?.GetAttribute("formmethod") ?? form.Method;
        if (string.Equals(method, "dialog", StringComparison.OrdinalIgnoreCase))
            return;

        const string urlEncoded = "application/x-www-form-urlencoded";
        var encoding = submitter?.GetAttribute("formenctype") ?? form.Enctype;
        if (string.Equals(method, "post", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(encoding) && !string.Equals(encoding, urlEncoded, StringComparison.OrdinalIgnoreCase))
            return;

        if (!scripted)
        {
            if (!form.NoValidate && submitter?.HasAttribute("formnovalidate") != true && !form.CheckValidity())
                return;

            if (!RaiseDocumentEvent(form, "submit", cancelable: true))
                return;
        }

        var request = submitter is null ? form.GetSubmission() : form.GetSubmission(submitter);
        using var body = request?.Body;
        if (request is null || !Uri.TryCreate(request.Target.Href, UriKind.Absolute, out var address))
            return;

        if (request.Method == TervForge.HtmlRenderer.HtmlParser.Io.HttpMethod.Get)
        {
            submitted(this, new HtmlFormSubmittedEventArgs(address));
        }
        else if (request.Method == TervForge.HtmlRenderer.HtmlParser.Io.HttpMethod.Post && body is not null &&
            string.Equals(request.MimeType, urlEncoded, StringComparison.OrdinalIgnoreCase))
        {
            using var buffer = new MemoryStream();
            body.CopyTo(buffer);
            submitted(this, new HtmlFormSubmittedEventArgs(address) { PostBody = buffer.ToArray() });
        }
    }

    private void BlurTextInput()
    {
        var input = GetFocusedTextInput();
        _textInput = null;
        if (input is null)
            return;

        input.DoBlur();
        ScheduleFormRepaint(input);
    }

    private IHtmlElement? GetFocusedTextInput()
    {
        var focused = (Document?.Dom ?? _parsedDocument)?.ActiveElement ??
            (_textInput is { IsFocused: true } previous ? previous : null);
        return focused is IHtmlElement element && element.IsConnected() && !element.IsDisabled() &&
            element is IHtmlInputElement { Type: "text" or "search" } or IHtmlTextAreaElement
            ? element : null;
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        // Keys released while another control has focus never report their keyup here.
        _keysDown.Clear();
        _spacePressedInput = null;
        BlurTextInput();
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (!e.Handled && GetFocusedTextInput() is { } input && !string.IsNullOrEmpty(e.Text))
        {
            InsertText(input, e.Text, "insertText");
            e.Handled = true;
        }
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // A keydown for a key that is still held down is the system's key repeat.
        _keyRepeat = e.PhysicalKey != PhysicalKey.None && !_keysDown.Add(e.PhysicalKey);
        if (e.Handled)
            return;
        if (e.Key == Key.Space && GetFocusedCheckableInput() is { } checkable)
        {
            _spacePressedInput = RaiseDocumentEvent(checkable, "keydown", cancelable: true, keyboard: e)
                ? checkable : null;
            e.Handled = true;
            return;
        }
        if (ActivateFocusedSummary(e))
            return;
        if (GetFocusedTextInput() is not { } input)
            return;
        if (!RaiseDocumentEvent(input, "keydown", cancelable: true, keyboard: e))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter && input is IHtmlTextAreaElement)
        {
            InsertText(input, "\n", "insertLineBreak");
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && input is IHtmlInputElement { Form: { } form })
        {
            e.Handled = true;
            var submitter = form.Elements.OfType<IHtmlElement>().FirstOrDefault(IsSubmitButton);
            if (submitter is not null ? !submitter.IsDisabled() : HasSingleImplicitField(form))
                SubmitForm(form, submitter);
        }
        else if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None)
        {
            var (value, start, end) = ReadTextSelection(input);
            if (start == end && start > 0)
                start = StringInfo.ParseCombiningCharacters(value[..start])[^1];
            ReplaceText(input, value, start, end, "", "deleteContentBackward");
            e.Handled = true;
        }
        else if (e.Key == Key.A && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            var (value, _, _) = ReadTextSelection(input);
            SelectText(input, 0, value.Length);
            ScheduleFormRepaint(input);
            e.Handled = true;
        }
        else if (e.Key == Key.V && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta &&
            TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            e.Handled = true;
            try
            {
                var text = await clipboard.TryGetTextAsync();
                if (GetFocusedTextInput() == input && text is not null)
                    InsertText(input, text, "insertFromPaste");
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning($"TervForge.HtmlRenderer: pasting text failed: {exception.GetType().Name}");
            }
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        _keysDown.Remove(e.PhysicalKey);
        if (e.Key == Key.Space)
        {
            var pressed = _spacePressedInput;
            _spacePressedInput = null;
            if (!e.Handled && GetFocusedCheckableInput() is { } checkable)
            {
                var harness = _interaction;
                if (RaiseDocumentEvent(checkable, "keyup", cancelable: true, keyboard: e) &&
                    pressed == checkable && harness is not null && ReferenceEquals(_interaction, harness) &&
                    GetFocusedCheckableInput() == checkable)
                    ActivateCheckableInput(checkable, harness);
                e.Handled = true;
                return;
            }
        }
        if (!e.Handled && GetFocusedTextInput() is { } input)
            e.Handled = !RaiseDocumentEvent(input, "keyup", cancelable: true, keyboard: e);
    }

    private IHtmlInputElement? GetFocusedCheckableInput() =>
        (Document?.Dom ?? _parsedDocument)?.ActiveElement is IHtmlInputElement input &&
        IsCheckable(input) && !input.IsDisabled() && input.IsConnected() ? input : null;

    private static bool HasSingleImplicitField(IHtmlFormElement form) =>
        form.Elements.OfType<IHtmlInputElement>().Count(input => input.Type is
            "text" or "search" or "url" or "tel" or "email" or "password" or "date" or "month" or
            "week" or "time" or "datetime-local" or "number") == 1;

    private void InsertText(IHtmlElement input, string text, string inputType)
    {
        text = input is IHtmlTextAreaElement
            ? text.Replace("\r\n", "\n").Replace('\r', '\n')
            : text.Replace("\r", "").Replace("\n", "");
        var (value, start, end) = ReadTextSelection(input);
        if (int.TryParse(input.GetAttribute("maxlength"), NumberStyles.None, CultureInfo.InvariantCulture, out var maximum))
        {
            var length = Math.Min(text.Length, Math.Max(0, maximum - (value.Length - (end - start))));
            if (length > 0 && length < text.Length && char.IsHighSurrogate(text[length - 1]))
                length--;
            text = text[..length];
        }

        if (text.Length > 0)
            ReplaceText(input, value, start, end, text, inputType);
    }

    private void ReplaceText(IHtmlElement input, string value, int start, int end, string text, string inputType)
    {
        if (input.IsDisabled() || input is IHtmlInputElement { IsReadOnly: true } or IHtmlTextAreaElement { IsReadOnly: true })
            return;

        var edited = string.Concat(value.AsSpan(0, start), text.AsSpan(), value.AsSpan(end));
        if (value == edited)
            return;

        if (input is IHtmlInputElement singleLine)
            HtmlTextInputState.SetEditedValue(singleLine, edited);
        else if (input is IHtmlTextAreaElement textArea)
            textArea.Value = edited;

        var caret = start + text.Length;
        SelectText(input, caret, caret);
        // a line break and a deletion carry no data (Input Events 2 §4.2)
        RaiseDocumentEvent(input, "input", cancelable: false,
            textInput: new HtmlTextInput(inputType, inputType is "insertText" or "insertFromPaste" ? text : null));
        ScheduleFormRepaint(input);
    }

    private static (string Value, int Start, int End) ReadTextSelection(IHtmlElement input)
    {
        var (value, start, end) = input switch
        {
            IHtmlInputElement singleLine => (singleLine.Value ?? "", singleLine.SelectionStart, singleLine.SelectionEnd),
            IHtmlTextAreaElement textArea => (textArea.Value ?? "", textArea.SelectionStart, textArea.SelectionEnd),
            _ => ("", 0, 0),
        };
        start = Math.Clamp(start, 0, value.Length);
        return (value, start, Math.Clamp(end, start, value.Length));
    }

    private static void SelectText(IHtmlElement input, int start, int end)
    {
        if (input is IHtmlInputElement singleLine)
            singleLine.Select(start, end, "none");
        else if (input is IHtmlTextAreaElement textArea)
            textArea.Select(start, end, "none");
    }

    private static void CollapseSelection(IHtmlElement input)
    {
        var (value, _, _) = ReadTextSelection(input);
        SelectText(input, value.Length, value.Length);
    }

    private void ScheduleFormRepaint(IHtmlElement input)
    {
        if (ReferenceEquals(input.Owner, Document?.Dom ?? _parsedDocument))
            QueueDocumentRefresh([input]);
    }
}
