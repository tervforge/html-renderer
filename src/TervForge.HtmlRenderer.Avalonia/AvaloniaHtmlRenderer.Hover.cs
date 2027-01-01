using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Avalonia;

/// <summary>
/// What the pointer does over the page without a button pressed, as a browser has it: the
/// element under it is hovered (its <c>:hover</c> rules apply and the page hears the mouse
/// events), the cursor is the one its <c>cursor</c> asks for, and its <c>title</c> shows as a
/// tool tip once the pointer rests on it.
/// </summary>
public sealed partial class AvaloniaHtmlRenderer
{
    // how long the pointer rests on an element before its title shows, as in browsers
    private static readonly TimeSpan ToolTipDelay = TimeSpan.FromMilliseconds(500);

    private static readonly Dictionary<StandardCursorType, Cursor> Cursors = [];

    // where the pointer is over the control, or null once it left
    private Point? _hoverPoint;
    // a hover change waits for a turn of the page's scripts to end (see DocumentLock)
    private bool _hoverQueued;
    // what is to be hovered then, read by the thread that waits
    private volatile IElement? _hoverTarget;
    // the element the page last heard the pointer is over, and the document it heard that in
    private (IDomHarness Harness, IElement? Element)? _hoverRaised;
    private StandardCursorType _cursorType = StandardCursorType.Arrow;

    /// <summary>The cursor the element under the pointer asks for.</summary>
    internal StandardCursorType HoverCursorType => _cursorType;
    private string? _toolTipText;
    private DispatcherTimer? _toolTipTimer;

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        UpdateHover(null);
    }

    private void UpdateHover(Point? point)
    {
        _hoverPoint = point;
        ApplyHover();
    }

    private void ApplyHover()
    {
        var hit = _hoverPoint is { } point && _hitTestFrame is not null ? HitAt(point) : null;
        var element = hit?.Element;
        SetCursor(hit);
        ShowToolTip(element is null ? null : FindTitle(element));

        if (_interaction is not { } harness || (Document?.Dom ?? _parsedDocument) is not { } document)
            return;

        // the page hears of it at once, its styles follow once its scripts let go of the page
        var previous = _hoverRaised is { } raised && ReferenceEquals(raised.Harness, harness) ? raised.Element : null;
        if (!ReferenceEquals(previous, element))
        {
            _hoverRaised = (harness, element);
            RaiseHoverEvents(previous, element, _hoverPoint is { } at ? new Point(at.X, at.Y - PageScrollY) : null);
        }

        _hoverTarget = element;
        if (_hoverQueued || ReferenceEquals(harness.HoveredElement, element))
            return;

        // the hovered chain is restyled by the page's state, which a turn of its scripts may be reading
        var pageLock = document.Context.GetDocumentLock();
        if (pageLock.TryEnter())
        {
            try
            {
                harness.SetHoveredElement(element);
            }
            finally
            {
                pageLock.Exit();
            }

            QueueDocumentRefresh();
            return;
        }

        // waits in line: one turn follows another on a busy page, so trying now and then may take seconds
        _hoverQueued = true;
        Task.Run(() =>
        {
            lock (pageLock)
                harness.SetHoveredElement(_hoverTarget);

            Dispatcher.UIThread.Post(() =>
            {
                _hoverQueued = false;
                if (!ReferenceEquals(_interaction, harness))
                    return;

                QueueDocumentRefresh();
                ApplyHover();
            }, DispatcherPriority.Input);
        });
    }

    /// <summary>Gets what is hit at the point of the control in the frame shown.</summary>
    private HitTestResult? HitAt(Point point)
    {
        if (_hitTestFrame?.HitTestMap is not { } map)
            return null;

        return PageScrollY is > 0f and var scrollY && StickyLayout is { } layout && (layout.HasStickyBoxes || HasViewportAnchors(_displayList))
            ? layout.StickyHitTestMap(scrollY).HitTest(point.X, point.Y)
            : map.HitTest(point.X, point.Y);
    }

    // mouseout and mouseleave for what the pointer left, then mouseover and mouseenter for what it entered
    private void RaiseHoverEvents(IElement? previous, IElement? current, Point? clientPoint)
    {
        if (previous is not null && previous.IsConnected())
        {
            RaiseMouseEvent(previous, "mouseout", clientPoint);
            for (var element = previous; element is not null && !IsInclusiveAncestor(element, current); element = element.ParentElement)
                RaiseMouseEvent(element, "mouseleave", clientPoint);
        }

        if (current is null)
            return;

        RaiseMouseEvent(current, "mouseover", clientPoint);
        var entered = new List<IElement>();
        for (var element = current; element is not null && !IsInclusiveAncestor(element, previous); element = element.ParentElement)
            entered.Add(element);
        for (var i = entered.Count - 1; i >= 0; i--)
            RaiseMouseEvent(entered[i], "mouseenter", clientPoint);

        static bool IsInclusiveAncestor(IElement element, IElement? of) => of is not null && (ReferenceEquals(element, of) || element.Contains(of));
    }

    private void SetCursor(HitTestResult? hit)
    {
        var type = hit is { } result ? ToCursorType(result) : StandardCursorType.Arrow;
        if (type == _cursorType)
            return;

        _cursorType = type;
        if (!Cursors.TryGetValue(type, out var cursor))
            Cursors[type] = cursor = new Cursor(type);
        Cursor = cursor;
    }

    private static StandardCursorType ToCursorType(HitTestResult hit)
    {
        // the last keyword of the list, after any images, is what shows
        var value = hit.Cursor;
        var comma = value.LastIndexOf(',');
        var keyword = (comma < 0 ? value : value[(comma + 1)..]).Trim();

        return keyword switch
        {
            "pointer" or "grab" or "grabbing" => StandardCursorType.Hand,
            "text" or "vertical-text" => StandardCursorType.Ibeam,
            "wait" => StandardCursorType.Wait,
            "progress" => StandardCursorType.AppStarting,
            "help" => StandardCursorType.Help,
            "crosshair" or "cell" => StandardCursorType.Cross,
            "move" or "all-scroll" => StandardCursorType.SizeAll,
            "not-allowed" or "no-drop" => StandardCursorType.No,
            "ew-resize" or "col-resize" or "e-resize" or "w-resize" => StandardCursorType.SizeWestEast,
            "ns-resize" or "row-resize" or "n-resize" or "s-resize" => StandardCursorType.SizeNorthSouth,
            "copy" => StandardCursorType.DragCopy,
            "alias" => StandardCursorType.DragLink,
            "none" => StandardCursorType.None,
            "auto" => AutoCursorType(hit.Element),
            _ => StandardCursorType.Arrow,
        };
    }

    // `cursor: auto` is a hand over a link and a text cursor over a field, as in browsers
    private static StandardCursorType AutoCursorType(IElement element)
    {
        if (element is IHtmlTextAreaElement || element is IHtmlInputElement input && IsTextField(input))
            return StandardCursorType.Ibeam;

        for (IElement? current = element; current is not null; current = current.ParentElement)
            if (current is IHtmlAnchorElement or IHtmlAreaElement && current.HasAttribute("href"))
                return StandardCursorType.Hand;

        return StandardCursorType.Arrow;

        static bool IsTextField(IHtmlInputElement input) => input.Type?.ToLowerInvariant() is null or "" or "text" or "search" or "email" or "url" or "tel" or "password" or "number";
    }

    // the title of the nearest element with one: an empty title hides the ones around it
    private static string? FindTitle(IElement element)
    {
        for (IElement? current = element; current is not null; current = current.ParentElement)
            if (current.GetAttribute("title") is { } title)
                return string.IsNullOrWhiteSpace(title) ? null : title;

        return null;
    }

    private void ShowToolTip(string? text)
    {
        if (text == _toolTipText)
            return;

        HideToolTip();
        _toolTipText = text;
        ToolTip.SetTip(this, text);
        if (text is null)
            return;

        if (_toolTipTimer is null)
        {
            _toolTipTimer = new DispatcherTimer { Interval = ToolTipDelay };
            _toolTipTimer.Tick += (_, _) =>
            {
                _toolTipTimer.Stop();
                if (_toolTipText is not null && _hoverPoint is not null)
                    ToolTip.SetIsOpen(this, true);
            };
        }

        // not while a button is held, as in browsers
        if (_pressedAt is null)
            _toolTipTimer.Start();
    }

    private void HideToolTip()
    {
        _toolTipTimer?.Stop();
        ToolTip.SetIsOpen(this, false);
    }
}
