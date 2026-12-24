using System.Runtime.CompilerServices;
using SkiaSharp;
using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Skia.Skia;

/// <summary>
/// Skipping what a frame does not show. A display list is indexed once (and again when its
/// commands change) into a tree: a command, a push/pop scope with what it encloses, or a group of
/// consecutive siblings, each with the bounds it paints in, in the coordinates of the level it is
/// on. A frame walks the tree and passes over every node outside the canvas's clip, so a long page
/// costs what is visible on it rather than what is on it.
/// </summary>
sealed partial class SkiaRenderBackend
{
    // Siblings per group: a frame tests at most this many nodes per level it descends into.
    private const int GroupSize = 16;

    private static readonly SKRect Everywhere = new(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity);

    private static readonly ConditionalWeakTable<DisplayList, PaintIndex> PaintIndexes = new();

    private enum PaintNodeKind
    {
        Command,
        Scope,
        Group,
    }

    /// <summary>
    /// A command (<see cref="Start"/>), a scope from its push (<see cref="Start"/>) to its pop
    /// (<see cref="End"/>) around <see cref="Children"/>, or a group of <see cref="Children"/>.
    /// </summary>
    private sealed record PaintNode(PaintNodeKind Kind, int Start, int End, SKRect Bounds, PaintNode[] Children);

    /// <summary>The tree of a version of a display list; no roots when it cannot be culled.</summary>
    private sealed record PaintIndex(int Version, PaintNode[]? Roots);

    private static PaintNode[]? GetPaintIndex(DisplayList displayList)
    {
        if (PaintIndexes.TryGetValue(displayList, out var index) && index.Version == displayList.Version)
        {
            return index.Roots;
        }

        index = new PaintIndex(displayList.Version, BuildPaintIndex(displayList.Commands));
        PaintIndexes.AddOrUpdate(displayList, index);
        return index.Roots;
    }

    private static PaintNode[]? BuildPaintIndex(IReadOnlyList<RenderCommand> commands)
    {
        // A backdrop filter reads what was painted under it, which does not work on a part of the
        // page. (A filter paints outside what it filters by no more than its blurs and shadows
        // reach, which its scope's bounds include.)
        foreach (var command in commands)
        {
            if (command is DrawBackdropFilterCommand)
            {
                return null;
            }
        }

        var position = 0;
        var roots = ReadLevel(commands, ref position, null);

        // pushes and pops that do not pair up are drawn as they come, without culling
        return roots is null ? null : Group(roots);
    }

    /// <summary>
    /// Reads the nodes of one level: up to the pop of <paramref name="scope"/> (left at it), or
    /// to the end of the list for the top level. Null when pushes and pops do not pair up.
    /// </summary>
    private static List<PaintNode>? ReadLevel(IReadOnlyList<RenderCommand> commands, ref int position, Type? scope)
    {
        var nodes = new List<PaintNode>();

        for (; position < commands.Count; position++)
        {
            var command = commands[position];

            if (PoppedScope(command) is { } popped)
            {
                return popped == scope ? nodes : null;
            }

            if (IsPush(command))
            {
                var start = position++;
                var children = ReadLevel(commands, ref position, command is PushClipShapeCommand ? typeof(PushClipCommand) : command.GetType());

                if (children is null || position >= commands.Count)
                {
                    return null;
                }

                var grouped = Group(children);
                nodes.Add(new PaintNode(PaintNodeKind.Scope, start, position, ScopeBounds(command, UnionOf(grouped)), grouped));
                continue;
            }

            // markers for selection and repainting paint nothing
            if (command is PushTextFragmentCommand or PopTextFragmentCommand or PaintAnchorCommand or PaintAnchorEndCommand or PushViewportAnchorCommand or PopViewportAnchorCommand)
            {
                continue;
            }

            nodes.Add(new PaintNode(PaintNodeKind.Command, position, position, CommandBounds(command), []));
        }

        return scope is null ? nodes : null;
    }

    private static bool IsPush(RenderCommand command) =>
        command is PushClipCommand or PushClipShapeCommand or PushTransformCommand or PushOpacityCommand or PushBlendModeCommand or PushMaskCommand or PushFilterCommand;

    /// <summary>The type of the push the command pops, if it is a pop.</summary>
    private static Type? PoppedScope(RenderCommand command) => command switch
    {
        PopClipCommand => typeof(PushClipCommand),
        PopTransformCommand => typeof(PushTransformCommand),
        PopOpacityCommand => typeof(PushOpacityCommand),
        PopBlendModeCommand => typeof(PushBlendModeCommand),
        PopMaskCommand => typeof(PushMaskCommand),
        PopFilterCommand => typeof(PushFilterCommand),
        _ => null,
    };

    /// <summary>Puts runs of siblings into groups until a level has few enough nodes.</summary>
    private static PaintNode[] Group(List<PaintNode> nodes)
    {
        while (nodes.Count > GroupSize)
        {
            var groups = new List<PaintNode>((nodes.Count + GroupSize - 1) / GroupSize);

            for (var start = 0; start < nodes.Count; start += GroupSize)
            {
                var members = nodes.GetRange(start, Math.Min(GroupSize, nodes.Count - start)).ToArray();
                groups.Add(new PaintNode(PaintNodeKind.Group, members[0].Start, members[^1].End, UnionOf(members), members));
            }

            nodes = groups;
        }

        return [.. nodes];
    }

    private static SKRect UnionOf(PaintNode[] nodes)
    {
        var bounds = SKRect.Empty;
        var any = false;

        foreach (var node in nodes)
        {
            if (node.Bounds.IsEmpty)
            {
                continue;
            }

            bounds = any ? SKRect.Union(bounds, node.Bounds) : node.Bounds;
            any = true;
        }

        return bounds;
    }

    /// <summary>Where a scope paints, from where what it encloses paints.</summary>
    private static SKRect ScopeBounds(RenderCommand push, SKRect content)
    {
        if (content.IsEmpty)
        {
            return content;
        }

        switch (push)
        {
            case PushClipCommand clip:
                var clipRect = ToSkRect(clip.Rect);
                clipRect.Inflate(1, 1);
                return SKRect.Intersect(content, clipRect) is { IsEmpty: false } clipped ? clipped : SKRect.Empty;
            case PushTransformCommand transform:
                if (!IsFinite(content))
                {
                    return Everywhere;
                }

                var t = transform.Transform;
                var matrix = new SKMatrix(t.A, t.C, t.E, t.B, t.D, t.F, 0f, 0f, 1f);
                var mapped = matrix.MapRect(content);
                return IsFinite(mapped) ? mapped : Everywhere;
            case PushFilterCommand filter:
                return FilterBounds(filter.Functions, content);
            default:
                // opacity, blending and masks paint no more than what they enclose
                return content;
        }
    }

    /// <summary>
    /// Where a filter chain paints, from where what it filters paints: a blur reaches three sigmas
    /// (sigma being half its radius) and a drop shadow adds an offset, blurred copy. The color
    /// functions keep transparent pixels transparent, so they paint no more than their input.
    /// </summary>
    private static SKRect FilterBounds(IReadOnlyList<RenderFilterFunction> functions, SKRect content)
    {
        if (!IsFinite(content))
        {
            return Everywhere;
        }

        var bounds = content;

        foreach (var function in functions)
        {
            var reach = Math.Max(0f, function.Amount) * 1.5f;

            switch (function.Kind)
            {
                case RenderFilterFunctionKind.Blur:
                    // three standard deviations
                    bounds.Inflate(reach * 2f, reach * 2f);
                    break;
                case RenderFilterFunctionKind.DropShadow:
                    var shadow = bounds;
                    shadow.Offset(function.OffsetX, function.OffsetY);
                    shadow.Inflate(reach, reach);
                    bounds = SKRect.Union(bounds, shadow);
                    break;
            }
        }

        bounds.Inflate(1, 1);
        return IsFinite(bounds) ? bounds : Everywhere;
    }

    private static bool IsFinite(SKRect rect) =>
        float.IsFinite(rect.Left) && float.IsFinite(rect.Top) && float.IsFinite(rect.Right) && float.IsFinite(rect.Bottom);

    /// <summary>Where a command paints, generously: being drawn needlessly costs only time.</summary>
    private static SKRect CommandBounds(RenderCommand command)
    {
        SKRect bounds;

        switch (command)
        {
            case FillRectCommand fill:
                bounds = ToSkRect(fill.Rect);
                break;
            case StrokeRoundedRectCommand stroke:
                bounds = ToSkRect(stroke.Rect);
                bounds.Inflate(Math.Abs(stroke.StrokeWidth), Math.Abs(stroke.StrokeWidth));
                break;
            case FillRingCommand ring:
                bounds = ToSkRect(ring.Outer);
                break;
            case DrawImageCommand image:
                bounds = ToSkRect(image.Rect);
                break;
            case DrawBorderImageCommand borderImage:
                bounds = ToSkRect(borderImage.Area);
                break;
            case DrawSubframeCommand subframe:
                bounds = ToSkRect(subframe.Viewport);
                break;
            case DrawBoxShadowCommand { Shadow: var shadow } boxShadow:
                bounds = ToSkRect(boxShadow.BorderBoxRect);

                if (!shadow.Inset)
                {
                    // the blur reaches three sigmas, sigma being half the blur radius
                    var reach = Math.Max(0f, shadow.SpreadRadius) + (Math.Max(0f, shadow.BlurRadius) * 1.5f);
                    bounds.Offset(shadow.OffsetX, shadow.OffsetY);
                    bounds.Inflate(reach, reach);
                }

                break;
            case DrawTextCommand text:
                bounds = TextBounds(text.Text, text.X, text.Y, text.FontSize, text.LetterSpacing);

                if (float.IsFinite(text.DecorationThickness))
                {
                    // a thick or wavy line grows away from the text
                    var thickness = Math.Abs(text.DecorationThickness) * 3f;
                    bounds.Inflate(thickness, thickness);
                }

                if (text.Underline && float.IsFinite(text.UnderlineOffset))
                {
                    // the underline reaches below the glyph box by the offset
                    bounds.Inflate(0f, Math.Abs(text.UnderlineOffset));
                }

                break;
            case DrawTextShadowCommand shadow:
                bounds = TextBounds(shadow.Text, shadow.X, shadow.Y, shadow.FontSize, shadow.LetterSpacing);
                var blur = Math.Max(0f, shadow.BlurRadius) * 1.5f;
                bounds.Inflate(blur, blur);
                break;
            default:
                return Everywhere;
        }

        bounds.Inflate(1, 1);
        return IsFinite(bounds) ? bounds : Everywhere;
    }

    /// <summary>
    /// Bounds a line of text cannot paint outside of, without shaping it: no glyph is two ems
    /// wide or reaches three ems above or two below the baseline (decorations included), and a
    /// fallback or italic overhang stays within the extra two ems on each side.
    /// </summary>
    private static SKRect TextBounds(string text, float x, float y, float fontSize, float letterSpacing)
    {
        var size = Math.Abs(fontSize);
        var width = ((text.Length + 2) * size * 2f) + (text.Length * Math.Abs(letterSpacing));
        return new SKRect(x - (size * 2f), y - (size * 3f), x + width, y + (size * 2f));
    }

    /// <summary>
    /// Gets where a display list paints differently from the one it was made from by replacing
    /// commands in place (e.g. the transform of a box turning, or its color), in the coordinates
    /// of the lists: what has to be painted again of what the earlier list painted. Empty if they
    /// paint the same commands, null if that is not known (e.g. commands were added or removed,
    /// or one paints anywhere).
    /// </summary>
    /// <param name="before">The earlier list.</param>
    /// <param name="after">The list made from it.</param>
    public static RenderRect? GetChangedBounds(DisplayList before, DisplayList after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var beforeCommands = before.Commands;
        var afterCommands = after.Commands;

        if (beforeCommands.Count != afterCommands.Count)
        {
            return null;
        }

        List<int>? replaced = null;

        for (var index = 0; index < afterCommands.Count; index++)
        {
            if (!ReferenceEquals(beforeCommands[index], afterCommands[index]))
            {
                (replaced ??= []).Add(index);
            }
        }

        if (replaced is null)
        {
            return new RenderRect(0f, 0f, 0f, 0f);
        }

        if (GetPaintIndex(before) is not { } beforeRoots || GetDerivedPaintIndex(before, beforeRoots, after, replaced) is not { } afterRoots)
        {
            return null;
        }

        var changed = SKRect.Empty;

        foreach (var index in replaced)
        {
            if (!TryGetPageBounds(beforeRoots, beforeCommands, index, out var was) || !TryGetPageBounds(afterRoots, afterCommands, index, out var now))
            {
                return null;
            }

            foreach (var bounds in (ReadOnlySpan<SKRect>)[was, now])
            {
                if (bounds.IsEmpty)
                {
                    continue;
                }

                if (!IsFinite(bounds))
                {
                    return null;
                }

                changed = changed.IsEmpty ? bounds : SKRect.Union(changed, bounds);
            }
        }

        if (changed.IsEmpty)
        {
            return new RenderRect(0f, 0f, 0f, 0f);
        }

        // antialiased edges reach into the pixels around
        changed.Inflate(2f, 2f);
        return new RenderRect(changed.Left, changed.Top, changed.Width, changed.Height);
    }

    /// <summary>
    /// Gets the tree of a list made from another by replacing commands with ones of the same kind
    /// (see GetChangedBounds): the tree of the other one, with the nodes on the way to each
    /// replaced command made anew, instead of indexing the whole list again for every frame.
    /// </summary>
    private static PaintNode[]? GetDerivedPaintIndex(DisplayList before, PaintNode[] beforeRoots, DisplayList after, List<int> replaced)
    {
        if (PaintIndexes.TryGetValue(after, out var known) && known.Version == after.Version)
        {
            return known.Roots;
        }

        var roots = beforeRoots;

        foreach (var index in replaced)
        {
            // a push for a draw (or the other way round) makes other scopes
            if (before.Commands[index].GetType() != after.Commands[index].GetType())
            {
                return GetPaintIndex(after);
            }

            roots = Rebuild(roots, index);
        }

        PaintIndexes.AddOrUpdate(after, new PaintIndex(after.Version, roots));
        return roots;

        PaintNode[] Rebuild(PaintNode[] nodes, int index)
        {
            for (var position = 0; position < nodes.Length; position++)
            {
                var node = nodes[position];

                if (node.Start > index || index > node.End)
                {
                    continue;
                }

                var copy = (PaintNode[])nodes.Clone();
                copy[position] = node.Kind switch
                {
                    PaintNodeKind.Command => node with { Bounds = CommandBounds(after.Commands[index]) },
                    PaintNodeKind.Group => Regroup(node, Rebuild(node.Children, index)),
                    // the push or pop of the scope itself, or of something it encloses
                    _ => Rescope(node, node.Start == index || node.End == index ? node.Children : Rebuild(node.Children, index)),
                };
                return copy;
            }

            // a marker, which paints nothing
            return nodes;
        }

        static PaintNode Regroup(PaintNode node, PaintNode[] children) => node with { Bounds = UnionOf(children), Children = children };

        PaintNode Rescope(PaintNode node, PaintNode[] children) =>
            node with { Bounds = ScopeBounds(after.Commands[node.Start], UnionOf(children)), Children = children };
    }

    /// <summary>
    /// Gets where the command at the index paints (a push with all it encloses), in the
    /// coordinates of the list: mapped out through the scopes around it. Nothing for a marker.
    /// </summary>
    private static bool TryGetPageBounds(PaintNode[] roots, IReadOnlyList<RenderCommand> commands, int index, out SKRect bounds)
    {
        var scopes = new List<RenderCommand>();
        var nodes = roots;
        bounds = SKRect.Empty;

        while (true)
        {
            PaintNode? found = null;

            foreach (var node in nodes)
            {
                if (node.Start <= index && index <= node.End)
                {
                    found = node;
                    break;
                }
            }

            // a marker paints nothing, nor does a scope's pop on its own
            if (found is null)
            {
                return true;
            }

            if (found.Kind == PaintNodeKind.Group)
            {
                nodes = found.Children;
                continue;
            }

            // the command, or the push or pop of a scope with all it encloses
            if (found.Kind == PaintNodeKind.Command || found.Start == index || found.End == index)
            {
                bounds = found.Bounds;
                break;
            }

            scopes.Add(commands[found.Start]);
            nodes = found.Children;
        }

        for (var scope = scopes.Count - 1; scope >= 0 && !bounds.IsEmpty; scope--)
        {
            bounds = ScopeBounds(scopes[scope], bounds);
        }

        return true;
    }

    /// <summary>Draws the nodes that reach into the canvas's clip, in order.</summary>
    private static void DrawNodes(SKCanvas canvas, PaintNode[] nodes, IReadOnlyList<RenderCommand> commands, FontFaceSet fonts, DrawState state, SKRect clip)
    {
        foreach (var node in nodes)
        {
            var bounds = node.Bounds;

            if (!(bounds.Left <= clip.Right && clip.Left <= bounds.Right && bounds.Top <= clip.Bottom && clip.Top <= bounds.Bottom) || bounds.IsEmpty)
            {
                continue;
            }

            switch (node.Kind)
            {
                case PaintNodeKind.Command:
                    DrawCommand(canvas, commands[node.Start], fonts, state);
                    break;
                case PaintNodeKind.Group:
                    DrawNodes(canvas, node.Children, commands, fonts, state, clip);
                    break;
                case PaintNodeKind.Scope when IsFinite(bounds) && commands[node.Start] is PushOpacityCommand or PushBlendModeCommand or PushFilterCommand:
                    // the layer only needs to hold what the scope paints, not the whole canvas
                    PushLayer(canvas, commands[node.Start], bounds);
                    DrawNodes(canvas, node.Children, commands, fonts, state, canvas.LocalClipBounds);
                    DrawCommand(canvas, commands[node.End], fonts, state);
                    break;
                case PaintNodeKind.Scope:
                    DrawCommand(canvas, commands[node.Start], fonts, state);
                    // what a push sets up (a clip, a transform) changes what is visible inside it
                    DrawNodes(canvas, node.Children, commands, fonts, state, canvas.LocalClipBounds);
                    DrawCommand(canvas, commands[node.End], fonts, state);
                    break;
            }
        }
    }
}
