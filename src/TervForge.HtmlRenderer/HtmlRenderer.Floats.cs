namespace TervForge.HtmlRenderer;

using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Floats (<c>float: left|right</c>) and <c>clear</c>.
/// </summary>
/// <remarks>
/// Every block formatting context owns one <see cref="FloatArea"/>, holding the margin boxes of
/// the floats placed in it so far, in absolute coordinates. Ordinary blocks share their parent's
/// area, so the line boxes of every later block in the same context wrap around a float, line by
/// line; boxes that establish a new block formatting context get a fresh area and, as a whole,
/// avoid the floats of the outer one.
/// </remarks>
public sealed partial class HtmlRenderer
{
    private sealed class FloatArea
    {
        private readonly List<PlacedFloat> _floats = [];

        public bool IsEmpty => _floats.Count == 0;

        private readonly record struct PlacedFloat(float Left, float Top, float Right, float Bottom, bool IsLeft);

        /// <summary>
        /// The free horizontal band within <paramref name="containerLeft"/>..<paramref name="containerRight"/>
        /// for content spanning <paramref name="top"/>..<paramref name="top"/>+<paramref name="height"/>.
        /// </summary>
        public (float Left, float Right) GetBand(float top, float height, float containerLeft, float containerRight)
        {
            var left = containerLeft;
            var right = containerRight;
            var bottom = top + Math.Max(height, 0.01f);

            foreach (var placed in _floats)
            {
                if (placed.Top >= bottom || placed.Bottom <= top)
                {
                    continue;
                }

                if (placed.IsLeft)
                {
                    left = Math.Max(left, placed.Right);
                }
                else
                {
                    right = Math.Min(right, placed.Left);
                }
            }

            return (left, Math.Max(left, right));
        }

        /// <summary>
        /// Whether any float reaches below <paramref name="y"/> - i.e. whether content starting
        /// there may have to flow around one.
        /// </summary>
        public bool HasFloatsBelow(float y)
        {
            foreach (var placed in _floats)
            {
                if (placed.Bottom > y)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The nearest float bottom below <paramref name="y"/>, where the free band can widen next,
        /// or <see cref="float.NaN"/> when no float ends below it.
        /// </summary>
        public float NextBottomBelow(float y)
        {
            var next = float.NaN;

            foreach (var placed in _floats)
            {
                if (placed.Bottom > y && (float.IsNaN(next) || placed.Bottom < next))
                {
                    next = placed.Bottom;
                }
            }

            return next;
        }

        /// <summary>
        /// The position a box with <c>clear: <paramref name="clear"/></c> has to start at, or
        /// <see cref="float.NaN"/> when it clears nothing.
        /// </summary>
        public float GetClearance(string clear)
        {
            var clearsLeft = clear is "left" or "both";
            var clearsRight = clear is "right" or "both";
            var clearance = float.NaN;

            foreach (var placed in _floats)
            {
                if ((placed.IsLeft && clearsLeft) || (!placed.IsLeft && clearsRight))
                {
                    clearance = float.IsNaN(clearance) ? placed.Bottom : Math.Max(clearance, placed.Bottom);
                }
            }

            return clearance;
        }

        /// <summary>
        /// The bottom of the lowest float, or <see cref="float.NaN"/> without any.
        /// </summary>
        public float Bottom
        {
            get
            {
                var bottom = float.NaN;

                foreach (var placed in _floats)
                {
                    bottom = float.IsNaN(bottom) ? placed.Bottom : Math.Max(bottom, placed.Bottom);
                }

                return bottom;
            }
        }

        /// <summary>
        /// Finds where a float's margin box of <paramref name="width"/> goes: at the first
        /// position at or below <paramref name="y"/> - and never above an earlier float - where
        /// it fits next to the floats already placed (or, if it fits nowhere, where nothing else
        /// is beside it).
        /// </summary>
        public (float X, float Y) Place(float width, float y, bool isLeft, float containerLeft, float containerRight)
        {
            foreach (var placed in _floats)
            {
                y = Math.Max(y, placed.Top);
            }

            while (true)
            {
                var (left, right) = GetBand(y, 0.01f, containerLeft, containerRight);
                var fits = right - left >= width - 0.01f;
                var next = NextBottomBelow(y);

                if (fits || float.IsNaN(next))
                {
                    return (isLeft ? left : right - width, y);
                }

                y = next;
            }
        }

        public void Add(float left, float top, float right, float bottom, bool isLeft) =>
            _floats.Add(new PlacedFloat(left, top, right, bottom, isLeft));

        /// <summary>How many floats were placed, to tell the one a box placed for itself.</summary>
        public int Count => _floats.Count;

        /// <summary>The floats with the commands they painted, in the order they were laid out.</summary>
        public List<PaintedFloat> Painted { get; } = [];

        /// <summary>
        /// Notes the commands of the float that was placed last (its margin box), which a flow
        /// paints over the backgrounds of the blocks after it (see RaiseFloatsAboveBlocks).
        /// </summary>
        public void AddPainted(IElement element, RenderCommand first, int count)
        {
            var placed = _floats[^1];
            Painted.Add(new PaintedFloat(element, first, count, placed.Top, placed.Bottom));
        }
    }

    /// <summary>A float as painted: its commands and the vertical extent of its margin box.</summary>
    private readonly record struct PaintedFloat(IElement Element, RenderCommand First, int Count, float Top, float Bottom);

    /// <summary>
    /// Moves the commands of the floats laid out in a flow above the blocks after them whose
    /// boxes they overlap (CSS 2.2 Appendix E: the backgrounds of the in-flow blocks of a stacking
    /// context paint first, then its floats). They are painted with the block whose flow placed
    /// them, which the backgrounds of the following blocks would cover otherwise. The commands go
    /// to the end of the flow's in-flow content, below what is positioned (see PaintOrder); the
    /// lines of the blocks they now paint over avoid them. A float whose commands moved can only
    /// be laid out again together with that flow (see LayoutSnapshot.MovesRaisedFloat).
    /// </summary>
    /// <param name="flowStart">The index of the flow's first command.</param>
    private static void RaiseFloatsAboveBlocks(
        IElement? flowRoot,
        FloatArea floats,
        int paintedStart,
        List<(int PaintedBefore, int PaintedAfter, RenderCommand? First, float Top, float Bottom)> blocks,
        List<(int StartIndex, int Count)> negativeZIndexRanges,
        DisplayList displayList,
        int flowStart,
        LayoutContext context)
    {
        var capture = s_layoutCapture.Value;

        // without the box of the flow, a later layout could not tell what it moved
        if (flowRoot is null && capture is { RaisedFloats: not null })
        {
            return;
        }

        List<PaintedFloat>? raised = null;

        for (var index = paintedStart; index < floats.Painted.Count; index++)
        {
            var painted = floats.Painted[index];
            var placedIn = -1;

            for (var block = 0; block < blocks.Count && placedIn < 0; block++)
            {
                if (index >= blocks[block].PaintedBefore && index < blocks[block].PaintedAfter)
                {
                    placedIn = block;
                }
            }

            for (var later = placedIn < 0 ? 0 : placedIn + 1; later < blocks.Count; later++)
            {
                var block = blocks[later];

                if (block.First is not null && block.PaintedBefore > index && block.Top < painted.Bottom && block.Bottom > painted.Top &&
                    !PaintsWithAncestor(painted.Element, flowRoot, context))
                {
                    (raised ??= []).Add(painted);
                    break;
                }
            }
        }

        if (raised is null)
        {
            return;
        }

        // where the floats and the boxes around them start, found in one pass over the flow
        var ranges = capture?.Ranges;
        var starts = new Dictionary<RenderCommand, int>(ReferenceEqualityComparer.Instance);
        var enclosing = new List<IElement>();

        foreach (var painted in raised)
        {
            starts[painted.First] = -1;

            for (var ancestor = painted.Element.ParentElement; ranges is not null && ancestor is not null && ancestor != flowRoot; ancestor = ancestor.ParentElement)
            {
                if (ranges.TryGetValue(ancestor, out var range) && !enclosing.Contains(ancestor))
                {
                    enclosing.Add(ancestor);
                    starts[range.First] = -1;
                }
            }
        }

        var commands = displayList.Commands;
        // a float inside an effect of a box in the flow (opacity, transform, clip...) paints within it
        var scopeDepth = 0;
        HashSet<RenderCommand>? inScope = null;

        for (var index = Math.Max(0, flowStart); index < commands.Count; index++)
        {
            if (starts.ContainsKey(commands[index]))
            {
                starts[commands[index]] = index;

                if (scopeDepth > 0)
                {
                    (inScope ??= new HashSet<RenderCommand>(ReferenceEqualityComparer.Instance)).Add(commands[index]);
                }
            }

            scopeDepth += commands[index] switch
            {
                PushClipCommand or PushClipShapeCommand or PushTransformCommand or PushOpacityCommand or PushFilterCommand or
                    PushBlendModeCommand or PushMaskCommand or PushViewportAnchorCommand or PushTextFragmentCommand => 1,
                PopClipCommand or PopTransformCommand or PopOpacityCommand or PopFilterCommand or
                    PopBlendModeCommand or PopMaskCommand or PopViewportAnchorCommand or PopTextFragmentCommand => -1,
                _ => 0,
            };
        }

        if (inScope is not null)
        {
            raised.RemoveAll(painted => inScope.Contains(painted.First));
        }

        if (raised.Count == 0)
        {
            return;
        }

        var moves = new List<(int StartIndex, int Count)>();

        foreach (var painted in raised)
        {
            var start = starts[painted.First];

            // the ranges of the boxes painted below their parent's flow are held as indices
            if (start < 0 || start + painted.Count > commands.Count)
            {
                return;
            }

            foreach (var (negativeStart, _) in negativeZIndexRanges)
            {
                if (negativeStart > start)
                {
                    return;
                }
            }

            moves.Add((start, painted.Count));
        }

        moves.Sort(static (a, b) => a.StartIndex.CompareTo(b.StartIndex));

        for (var index = 1; index < moves.Count; index++)
        {
            // a float inside a float moves with it
            if (moves[index].StartIndex < moves[index - 1].StartIndex + moves[index - 1].Count)
            {
                return;
            }
        }

        // the boxes between a float and the flow keep their other commands together
        foreach (var ancestor in enclosing)
        {
            var (first, count) = ranges![ancestor];

            if (starts[first] is not (>= 0 and var begin))
            {
                ranges.Remove(ancestor);
                continue;
            }

            var end = begin + count;
            var newFirst = begin;
            var newCount = count;

            // the moves are sorted: those inside take their commands out, and one at its start its first command
            foreach (var (moveStart, moveCount) in moves)
            {
                if (moveStart >= begin && moveStart + moveCount <= end)
                {
                    newCount -= moveCount;

                    if (moveStart == newFirst)
                    {
                        newFirst = moveStart + moveCount;
                    }
                }
            }

            if (newFirst >= end)
            {
                newFirst = -1;
            }

            if (newFirst < 0 || newCount <= 0)
            {
                ranges.Remove(ancestor);
            }
            else
            {
                ranges[ancestor] = (commands[newFirst], newCount);
            }
        }

        displayList.MoveRangesToEnd(moves);

        if (flowRoot is not null && capture is { RaisedFloats: { } raisedFloats })
        {
            foreach (var painted in raised)
            {
                raisedFloats[painted.Element] = flowRoot;
            }
        }
    }

    /// <summary>
    /// Whether a box between a float and its flow paints as one with its content (positioned,
    /// sticky, with a z-index, transform, filter or opacity), so the float stays inside it.
    /// </summary>
    private static bool PaintsWithAncestor(IElement element, IElement? flowRoot, LayoutContext context)
    {
        for (var ancestor = element.ParentElement; ancestor is not null && ancestor != flowRoot; ancestor = ancestor.ParentElement)
        {
            if (!context.StyleMapCache.TryGetValue(ancestor, out var style) ||
                GetPosition(style) is { Length: > 0 } position && !position.Equals("static", StringComparison.OrdinalIgnoreCase) ||
                HasExplicitZIndex(style) || HasTransformLikeEffect(style) || ParseCssOpacity(style) < 1f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a box lays out its contents in a block formatting context of its own, which keeps
    /// its floats inside and keeps the outer floats out.
    /// </summary>
    private static bool EstablishesBlockFormattingContext(Dictionary<string, string> styleMap, bool isFloat, bool isOutOfFlow, bool isAtomicInline, bool isFlexItem) =>
        isFloat || isOutOfFlow || isAtomicInline || isFlexItem ||
        ShouldClipOverflow(styleMap) ||
        GetDisplay(styleMap)?.Trim().ToLowerInvariant() is "flow-root" or "table-cell" or "table-caption" or "flex" or "grid" or "inline-flex" or "inline-grid" or "table" or "inline-table";
}

