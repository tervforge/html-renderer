using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed partial class AvaloniaHtmlRenderer
{
    private IDocument? _parsedDocument;
    private IDomHarness? _interaction;
    private HitTestMap? _hitTestMap;
    private Point? _pressedAt;
    private bool _dragged;

    /// <summary>Occurs when the user activates a link in the document.</summary>
    public event EventHandler<HtmlLinkClickedEventArgs>? LinkActivated;
    /// <summary>Reports document clicks, text input, and form submission to the host.</summary>
    public event EventHandler<HtmlDocumentEventArgs>? DocumentEvent;
    internal string SelectedText => _interaction?.SelectedText ?? string.Empty;

    internal void SelectAll()
    {
        _interaction?.SelectAllText();
        RepaintSelection();
    }

    internal void ClearSelection()
    {
        _interaction?.ClearTextSelection();
        RepaintSelection();
    }

    internal async Task CopySelectionAsync()
    {
        if (SelectedText is { Length: > 0 } text && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(text);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_interaction is not { } harness || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        Focus();
        var point = e.GetPosition(this);
        _pressedAt = point;
        _dragged = false;
        harness.BeginTextSelection(point.X, point.Y, e.ClickCount, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Pointer.Capture(this);
        RepaintSelection();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_pressedAt is not { } start || _interaction is not { } harness)
            return;

        var point = e.GetPosition(this);
        _dragged |= Math.Abs(point.X - start.X) > 3 || Math.Abs(point.Y - start.Y) > 3;
        if (_dragged && harness.IsSelectingText)
        {
            harness.ExtendTextSelection(point.X, point.Y);
            RepaintSelection();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressedAt is null || _interaction is not { } harness)
            return;

        var point = e.GetPosition(this);
        var activate = !_dragged && e.InitialPressMouseButton == MouseButton.Left;
        _pressedAt = null;
        harness.EndTextSelection();
        e.Pointer.Capture(null);
        if (!activate)
            return;

        IElement? hit;
        if (_hitTestMap is { } map)
        {
            hit = map.HitTest(point.X, point.Y)?.Element;
        }
        else
        {
            harness.MousePosition = (point.X, point.Y);
            hit = harness.HoveredElement;
        }

        if (hit is not null && (!RaiseDocumentEvent(hit, "click", cancelable: true) ||
            !ReferenceEquals(_interaction, harness)))
            return;

        if (ActivateFormControl(FindFormControl(hit)))
            return;

        for (var element = hit; element is not null; element = element.ParentElement)
        {
            if (element.LocalName == "a" && element.GetAttribute("href") is { Length: > 0 } href)
            {
                LinkActivated?.Invoke(this, new HtmlLinkClickedEventArgs(href)
                {
                    ResolvedLink = (element as IHtmlAnchorElement)?.Href,
                });
                break;
            }
        }
    }

    private bool RaiseDocumentEvent(IElement element, string type, bool cancelable)
    {
        if (DocumentEvent is not { } handler)
            return true;

        var args = new HtmlDocumentEventArgs(element, type, cancelable);
        handler(this, args);
        return !cancelable || !args.Handled;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pressedAt = null;
        _interaction?.EndTextSelection();
    }
}
