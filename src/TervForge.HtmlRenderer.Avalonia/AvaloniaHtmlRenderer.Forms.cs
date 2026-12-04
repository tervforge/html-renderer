using System.Globalization;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed partial class AvaloniaHtmlRenderer
{
    private IHtmlInputElement? _textInput;

    /// <summary>Occurs when the user submits a GET or URL-encoded POST form.</summary>
    public event EventHandler<HtmlFormSubmittedEventArgs>? FormSubmitted;

    /// <summary>Captures edited text fields in the currently rendered document.</summary>
    public HtmlTextInputState? CaptureTextInputState() =>
        (Document?.Dom ?? _parsedDocument) is { } document ? HtmlTextInputState.Capture(document) : null;

    private static IElement? FindFormControl(IElement? hit)
    {
        for (var element = hit; element is not null; element = element.ParentElement)
        {
            if (element is IHtmlInputElement or IHtmlButtonElement)
                return element;
            if (element is IHtmlLabelElement { Control: IElement control })
                return control;
            if (element is IHtmlAnchorElement)
                break;
        }

        return null;
    }

    private bool ActivateFormControl(IElement? control)
    {
        if (control is IHtmlInputElement input && input.Type is "text" or "search" && !input.IsDisabled())
        {
            if (_textInput != input)
            {
                BlurTextInput();
                _textInput = input;
                input.DoFocus();
            }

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

    private void SubmitForm(IHtmlFormElement form, IHtmlElement? submitter)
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

        if (!form.NoValidate && submitter?.HasAttribute("formnovalidate") != true && !form.CheckValidity())
            return;

        if (!RaiseDocumentEvent(form, "submit", cancelable: true))
            return;

        var request = submitter is null ? form.GetSubmission() : form.GetSubmission(submitter);
        using var body = request?.Body;
        if (request is null || !Uri.TryCreate(request.Target.Href, UriKind.Absolute, out var address))
            return;

        if (request.Method == AngleSharp.Io.HttpMethod.Get)
        {
            submitted(this, new HtmlFormSubmittedEventArgs(address));
        }
        else if (request.Method == AngleSharp.Io.HttpMethod.Post && body is not null &&
            string.Equals(request.MimeType, urlEncoded, StringComparison.OrdinalIgnoreCase))
        {
            using var buffer = new MemoryStream();
            body.CopyTo(buffer);
            submitted(this, new HtmlFormSubmittedEventArgs(address) { PostBody = buffer.ToArray() });
        }
    }

    private void BlurTextInput()
    {
        if (_textInput is not { } input)
            return;

        _textInput = null;
        input.DoBlur();
        ScheduleFormRepaint(input);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        BlurTextInput();
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (!e.Handled && _textInput is { } input && !string.IsNullOrEmpty(e.Text))
        {
            AppendText(input, e.Text);
            e.Handled = true;
        }
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _textInput is not { } input)
            return;

        if (e.Key == Key.Enter && input.Form is { } form)
        {
            e.Handled = true;
            var submitter = form.Elements.OfType<IHtmlElement>().FirstOrDefault(IsSubmitButton);
            if (submitter is not null ? !submitter.IsDisabled() : HasSingleImplicitField(form))
                SubmitForm(form, submitter);
        }
        else if (e.Key == Key.Back && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (!input.IsReadOnly && input.Value is { Length: > 0 } value)
            {
                HtmlTextInputState.SetEditedValue(input,
                    HasSelection(input) ? "" : value[..StringInfo.ParseCombiningCharacters(value)[^1]]);
                CollapseSelection(input);
                RaiseDocumentEvent(input, "input", cancelable: false);
                ScheduleFormRepaint(input);
            }
        }
        else if (e.Key == Key.A && e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Meta)
        {
            input.SelectAll();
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
                if (_textInput == input && text is not null)
                    AppendText(input, text);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning($"TervForge.HtmlRenderer: pasting text failed: {exception.GetType().Name}");
            }
        }
    }

    private static bool HasSingleImplicitField(IHtmlFormElement form) =>
        form.Elements.OfType<IHtmlInputElement>().Count(input => input.Type is
            "text" or "search" or "url" or "tel" or "email" or "password" or "date" or "month" or
            "week" or "time" or "datetime-local" or "number") == 1;

    private void AppendText(IHtmlInputElement input, string text)
    {
        if (input.IsReadOnly || input.IsDisabled())
            return;

        text = text.Replace("\r", "").Replace("\n", "");
        var value = HasSelection(input) ? "" : input.Value ?? "";
        if (int.TryParse(input.GetAttribute("maxlength"), NumberStyles.None, CultureInfo.InvariantCulture, out var maximum))
        {
            var length = Math.Min(text.Length, Math.Max(0, maximum - value.Length));
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
                length--;
            text = text[..length];
        }

        if (text.Length != 0)
        {
            HtmlTextInputState.SetEditedValue(input, value + text);
            CollapseSelection(input);
            RaiseDocumentEvent(input, "input", cancelable: false);
            ScheduleFormRepaint(input);
        }
    }

    private static bool HasSelection(IHtmlInputElement input) => input.SelectionEnd > input.SelectionStart;

    private static void CollapseSelection(IHtmlInputElement input)
    {
        var end = input.Value?.Length ?? 0;
        input.Select(end, end, "none");
    }

    private void ScheduleFormRepaint(IHtmlInputElement input)
    {
        if (ReferenceEquals(input.Owner, Document?.Dom ?? _parsedDocument))
            QueueDocumentRefresh([input]);
    }
}
