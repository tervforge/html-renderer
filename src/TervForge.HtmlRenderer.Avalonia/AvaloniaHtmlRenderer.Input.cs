using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Input.Platform;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

public sealed partial class AvaloniaHtmlRenderer
{
    private IDocument? _parsedDocument;
    private IDomHarness? _interaction;
    private RenderedFrame? _hitTestFrame;
    private Point? _pressedAt;
    private bool _dragged;
    private IElement? _disclosureFocus;

    /// <summary>Occurs when the user activates a link in the document.</summary>
    public event EventHandler<HtmlLinkClickedEventArgs>? LinkActivated;
    /// <summary>Reports document clicks, text input, and form submission to the host.</summary>
    public event EventHandler<HtmlDocumentEventArgs>? DocumentEvent;
    /// <summary>Occurs when pointer or keyboard activation flips a <c>details</c> element open
    /// after the author did not cancel the click; <c>WasOpen</c> is the state before the flip.</summary>
    public event EventHandler<HtmlDisclosureToggledEventArgs>? DisclosureToggled;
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
        HideToolTip();
        var point = e.GetPosition(this);
        _pressedAt = point;
        _dragged = false;
        var (clickCount, extend) = (e.ClickCount, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        // a press starts anew what is selected
        _selectionSteps.Clear();
        _selectionEnd = null;
        // selecting waits for the page, which may cancel it
        _selectionQueued = true;
        var press = ++_press;
        _pressPending = true;
        _sliderPoint = point;
        var slider = SliderAt(point);
        if (slider is null)
            Select(harness, () => harness.BeginTextSelection(point.X, point.Y, clickCount, extend));
        e.Pointer.Capture(this);
        RaiseMouseEvent("mousedown", point, proceed =>
        {
            if (press != _press)
                return;

            _pressPending = false;
            if (!proceed || slider is not null)
            {
                _selectionSteps.Clear();
                _selectionEnd = null;
            }

            ApplySelection();
            if (proceed && slider is not null)
                BeginSlider(slider);
        });
    }

    // what the pointer selects waits for a turn of the page's scripts to end (see DocumentLock)
    private readonly Queue<Action> _selectionSteps = new();
    private bool _selectionQueued;
    // counts the presses, and if the page has yet to say whether the last one may select text
    private int _press;
    private bool _pressPending;
    // where a drag that waits is by now
    private Point? _selectionEnd;

    private void Select(IDomHarness harness, Action step)
    {
        _selectionSteps.Enqueue(() =>
        {
            if (ReferenceEquals(_interaction, harness))
                step();
        });
        if (!_selectionQueued)
            ApplySelection();
    }

    private void ApplySelection()
    {
        if (_pressPending)
            return;

        _selectionQueued = false;
        if ((Document?.Dom ?? _parsedDocument) is not { } document)
        {
            _selectionSteps.Clear();
            return;
        }

        var pageLock = document.Context.GetDocumentLock();
        if (!pageLock.TryEnter())
        {
            _selectionQueued = true;
            DispatcherTimer.RunOnce(ApplySelection, BusyPageInterval);
            return;
        }

        try
        {
            while (_selectionSteps.TryDequeue(out var step))
                step();
            RepaintSelection();
        }
        finally
        {
            pageLock.Exit();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        UpdateHover(point);
        RaiseMouseEvent("mousemove", point);
        if (_pressedAt is not { } start || _interaction is not { } harness)
            return;

        _sliderPoint = point;
        MoveSlider();
        _dragged |= Math.Abs(point.X - start.X) > 3 || Math.Abs(point.Y - start.Y) > 3;
        if (!_dragged || !(harness.IsSelectingText || _selectionQueued))
            return;

        var isWaiting = _selectionEnd is not null;
        _selectionEnd = point;
        if (!isWaiting)
            Select(harness, () =>
            {
                if (_selectionEnd is { } end)
                    harness.ExtendTextSelection(end.X, end.Y);
                _selectionEnd = null;
            });
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_pressedAt is null || _interaction is not { } harness)
            return;

        var point = e.GetPosition(this);
        var activate = !_dragged && e.InitialPressMouseButton == MouseButton.Left;
        _pressedAt = null;
        EndSelection();
        e.Pointer.Capture(null);
        _sliderPoint = point;
        MoveSlider();
        RaiseMouseEvent("mouseup", point);
        EndSlider();
        if (!activate)
            return;

        IElement? hit;
        if (_hitTestFrame is not null)
        {
            hit = HitAt(point)?.Element;
        }
        else
        {
            harness.MousePosition = (point.X, point.Y);
            hit = harness.HoveredElement;
        }

        // shortcut: the page is only scrolled vertically here (Kadoty's viewer); subtract a horizontal scroll once there is one
        var clientPoint = new Point(point.X, point.Y - PageScrollY);

        if (hit is IHtmlInputElement input && IsCheckable(input))
        {
            ActivateCheckableInput(input, harness, clientPoint);
            return;
        }

        if (hit is not null && (!RaiseDocumentEvent(hit, "click", cancelable: true, clientPoint: clientPoint) ||
            !ReferenceEquals(_interaction, harness)))
            return;

        var control = FindFormControl(hit);
        if (control is IHtmlInputElement labeledInput && IsCheckable(labeledInput))
        {
            ActivateCheckableInput(labeledInput, harness, clientPoint);
            return;
        }

        if (ActivateFormControl(control))
            return;

        if (ActivateDisclosure(hit))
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

    // at the element under the pointer, or at the root if there is none, as while a drag goes on outside
    private void RaiseMouseEvent(string type, Point point, Action<bool>? completed = null)
    {
        if ((HitAt(point)?.Element ?? (Document?.Dom ?? _parsedDocument)?.DocumentElement) is { } element)
            RaiseMouseEvent(element, type, new Point(point.X, point.Y - PageScrollY), completed);
        else
            completed?.Invoke(true);
    }

    // does not wait for the page: its scripts may be busy for seconds, and the pointer moves on
    private void RaiseMouseEvent(IElement element, string type, Point? clientPoint, Action<bool>? completed = null) =>
        RaiseLater(element, type, cancelable: type is not ("mouseenter" or "mouseleave" or "pointercancel"), clientPoint, completed);

    private void RaiseLater(IElement element, string type, bool cancelable = false, Point? clientPoint = null, Action<bool>? completed = null)
    {
        var args = new HtmlDocumentEventArgs(element, type, cancelable)
        {
            ClientPoint = clientPoint,
            Buttons = _pressedAt is null ? 0 : 1,
            Completed = completed ?? (static _ => { }),
        };
        DocumentEvent?.Invoke(this, args);
        if (!args.IsDeferred)
            completed?.Invoke(!args.Cancelable || !args.Handled);
    }

    private bool RaiseDocumentEvent(IElement element, string type, bool cancelable, KeyEventArgs? keyboard = null,
        Point? clientPoint = null, HtmlTextInput? textInput = null)
    {
        if (DocumentEvent is not { } handler)
            return true;

        var args = new HtmlDocumentEventArgs(element, type, cancelable)
        {
            Keyboard = keyboard is null ? null : ReadKeyboard(keyboard),
            ClientPoint = clientPoint,
            TextInput = textInput,
        };
        handler(this, args);
        return !cancelable || !args.Handled;
    }

    /// <summary>
    /// Activation behavior of a summary element: the click reaches the first summary child of the
    /// parent details, which then flips its open state. A summary wrapped in a link activates the
    /// link instead, and nested details decide on their own; anything else leaves the focused
    /// summary behind unfocused.
    /// </summary>
    private bool ActivateDisclosure(IElement? hit)
    {
        var summary = hit is null ? null : FindDisclosureSummary(hit);
        if (summary is null)
        {
            _disclosureFocus = null;
            return false;
        }

        return ToggleDisclosureSummary(summary);
    }

    private bool ToggleDisclosureSummary(IElement summary)
    {
        if (summary.ParentElement is not IHtmlDetailsElement details || !IsFirstSummaryChild(details, summary))
        {
            _disclosureFocus = summary;
            return false;
        }

        var wasOpen = details.IsOpen;
        details.IsOpen = !wasOpen;
        _disclosureFocus = summary;
        QueueDocumentRefresh([details]);
        DisclosureToggled?.Invoke(this, new HtmlDisclosureToggledEventArgs(details, wasOpen));
        return true;
    }

    private static IElement? FindDisclosureSummary(IElement hit)
    {
        for (var element = hit; element is not null; element = element.ParentElement)
        {
            if (element is IHtmlAnchorElement { LocalName: "a" } && element.GetAttribute("href") is { Length: > 0 })
                break;
            if (element.LocalName == "summary")
                return element;
            if (element is IHtmlDetailsElement)
                break;
        }

        return null;
    }

    /// <summary>Whether the element is the first summary child of its parent details; only it
    /// carries activation behavior. https://html.spec.whatwg.org/multipage/interactive-elements.html#summary-for-its-parent-details</summary>
    private static bool IsFirstSummaryChild(IHtmlDetailsElement details, IElement summary) =>
        details.ChildNodes.FirstOrDefault(child => child is IElement { LocalName: "summary" }) is IElement first &&
        ReferenceEquals(first, summary);

    private bool ActivateFocusedSummary(KeyEventArgs e)
    {
        if (_disclosureFocus is not { LocalName: "summary" } summary || e.Key is not (Key.Enter or Key.Space))
            return false;
        if (!RaiseDocumentEvent(summary, "click", cancelable: true, keyboard: e))
            return true;

        e.Handled = true;
        ToggleDisclosureSummary(summary);
        return true;
    }

    // Physical keys held down, so a second keydown for the same key reports a repeat.
    private readonly HashSet<PhysicalKey> _keysDown = [];
    private bool _keyRepeat;

    private HtmlKeyboardEvent ReadKeyboard(KeyEventArgs e)
    {
        var (key, code) = e.Key switch
        {
            Key.Enter => ("Enter", 13), Key.Back => ("Backspace", 8), Key.Tab => ("Tab", 9),
            Key.Escape => ("Escape", 27), Key.Delete => ("Delete", 46), Key.Space => (" ", 32),
            Key.Left => ("ArrowLeft", 37), Key.Up => ("ArrowUp", 38), Key.Right => ("ArrowRight", 39),
            Key.Down => ("ArrowDown", 40), Key.Home => ("Home", 36), Key.End => ("End", 35),
            >= Key.A and <= Key.Z => (e.KeySymbol ?? e.Key.ToString().ToLowerInvariant(), (int)(e.Key - Key.A) + 65),
            _ => (e.KeySymbol ?? e.Key.ToString(), 0),
        };
        return new HtmlKeyboardEvent(key, code, e.KeyModifiers.HasFlag(KeyModifiers.Alt),
            e.KeyModifiers.HasFlag(KeyModifiers.Control), e.KeyModifiers.HasFlag(KeyModifiers.Shift),
            e.KeyModifiers.HasFlag(KeyModifiers.Meta), ReadKeyCode(e.PhysicalKey), ReadKeyLocation(e.PhysicalKey),
            e.RoutedEvent == KeyDownEvent && _keyRepeat);
    }

    /// <summary>The UI Events code value of a physical key. Avalonia names most keys the same way,
    /// apart from letters (A for KeyA) and the numeric keypad (NumPad1 for Numpad1).</summary>
    internal static string ReadKeyCode(PhysicalKey key) => key switch
    {
        PhysicalKey.None => string.Empty,
        >= PhysicalKey.A and <= PhysicalKey.Z => "Key" + key,
        _ when key.ToString() is var name && name.StartsWith("NumPad", StringComparison.Ordinal) => "Numpad" + name[6..],
        _ => key.ToString(),
    };

    internal static int ReadKeyLocation(PhysicalKey key) => key switch
    {
        PhysicalKey.ShiftLeft or PhysicalKey.ControlLeft or PhysicalKey.AltLeft or PhysicalKey.MetaLeft => 1,
        PhysicalKey.ShiftRight or PhysicalKey.ControlRight or PhysicalKey.AltRight or PhysicalKey.MetaRight => 2,
        _ when key.ToString().StartsWith("NumPad", StringComparison.Ordinal) => 3,
        _ => 0,
    };

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        var pressedAt = _pressedAt;
        _pressedAt = null;
        if (pressedAt is { } start)
        {
            ++_press;
            _pressPending = false;
            _selectionSteps.Clear();
            _selectionEnd = null;
            _selectionQueued = false;
            RaiseMouseEvent("pointercancel", _hoverPoint ?? start);
        }
        EndSlider();
        EndSelection();
    }

    private void EndSelection()
    {
        if (_interaction is not { } harness)
            return;

        // after the steps that still wait
        if (_selectionQueued)
            Select(harness, harness.EndTextSelection);
        else
            harness.EndTextSelection();
    }
}
