namespace TervForge.HtmlRenderer;

using System.Linq;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.CssParser.RenderTree;
using TervForge.HtmlRenderer.HtmlParser.Dom;
using TervForge.HtmlRenderer.Rendering;

/// <summary>
/// Moving the boxes after a block of a block flow that only got taller or shorter. Text changing
/// in a paragraph changes its height, and every box after it in the flow moves by as much, as
/// do the boxes after each block around it, up to the body. Laying all of them out again (as
/// the enclosing roots did) costs a full layout on most pages; moving them keeps their layout,
/// their metrics and their commands, shifted down (or up) by the difference.
/// </summary>
public sealed partial class HtmlRenderer
{
    internal sealed partial class LayoutSnapshot
    {
        // the boxes moved since the frame, with the range of their commands in the frame's display
        // list, which are moved as well, and the boxes grown around them, whose paint anchors know
        // their old height (see TryPatch)
        private readonly List<(IElement Element, float DeltaY, (RenderCommand First, int Count)? Range)> _moves = [];
        private readonly List<(IElement Element, float DeltaY)> _grown = [];
        // if the canvas background is to be painted down to where the content ends now
        private bool _canvasGrew;

        /// <summary>
        /// Moves what comes after an in-flow block that was laid out again and only changed its
        /// height, and grows the blocks around it, as long as nothing else depends on where these
        /// boxes are or how tall the blocks around are: each block on the way is one of an ordinary
        /// block flow that is as tall as its content and paints nothing of its own, and what comes
        /// after it in its flow are blocks of the flow without positioned, z-indexed or sticky boxes.
        /// The body is grown as children appended to it grow it (see TryAppend).
        /// </summary>
        /// <param name="root">The block laid out again.</param>
        /// <param name="deltaY">How much taller it got (negative if shorter).</param>
        /// <param name="onlyAsks">If nothing is to be moved, but only whether the boxes around allow it.</param>
        /// <returns>True if everything after it moved, false (with nothing changed) if the enclosing box is to be laid out.</returns>
        private bool TryMoveFollowing(IElement root, float deltaY, bool onlyAsks = false)
        {
            // a frame moves the boxes after one block at a time (see TryPatch)
            if (_isFrameLayout && (_appended.Count > 0 || _moves.Count > 0 || _grown.Count > 0))
            {
                return false;
            }

            var body = _document.Body;
            var documentElement = _document.DocumentElement;
            var moves = new List<IElement>();
            var grown = new List<IElement>();
            var growsBody = false;

            for (var current = root; ;)
            {
                // the floats a flow moved above the blocks after them are not among those that move
                if (current.ParentElement is not { } parent || HasRaisedFloats(parent) || !_containers.TryGetValue(parent, out var container) || !container.IsFlow ||
                    !_pass.Nodes.TryGetValue(parent, out var parentNode) || !TryCollectFollowing(parentNode, current, moves))
                {
                    return false;
                }

                if (parent == body)
                {
                    growsBody = true;
                    break;
                }

                if (!_context.StyleMapCache.TryGetValue(parent, out var styleMap) || !GrowsWithContent(styleMap, mustBeTransparent: true) ||
                    !_entries.TryGetValue(parent, out var entry) || !entry.IsInFlow || entry.Item is not null || entry.Result is not { LeftNoFloats: true } ||
                    !float.IsNaN(container.ContentHeight) ||
                    !_metrics.TryGetValue(parent, out var box) || box.OwnBox is not null || box.BorderBoxHeight <= 0f || box.BorderBoxHeight + deltaY <= 0f ||
                    (EstablishesBlockFormattingContext(styleMap, false, false, false, false) && HasFloats(parentNode)) ||
                    _stickies.Count > 0 || !IsAboveMaxY(entry, box))
                {
                    return false;
                }

                grown.Add(parent);
                current = parent;
            }

            // the body and the root grow as they do for appended children
            if (!growsBody || body is null || documentElement is null || _stickies.Count > 0 ||
                !_metrics.TryGetValue(body, out var bodyBox) || !_metrics.TryGetValue(documentElement, out var rootBox) || rootBox.OwnBox is not { } rootOwnBox ||
                !_context.StyleMapCache.TryGetValue(body, out var bodyStyle) || !_context.StyleMapCache.TryGetValue(documentElement, out var rootStyle) ||
                !FollowsContent(bodyStyle) || !FollowsContent(rootStyle) || PaintsAboveFlow(bodyStyle) || IsStackingContextInFlow(bodyStyle) || IsStickyPositioned(bodyStyle) ||
                !GrowsWithContent(bodyStyle, mustBeTransparent: !IsTransparent(rootStyle)) || bodyBox.BorderBoxHeight + deltaY <= 0f)
            {
                return false;
            }

            if (onlyAsks)
            {
                return true;
            }

            foreach (var moved in moves)
            {
                if (!_entries.TryGetValue(moved, out var entry) || (_metrics.TryGetValue(moved, out var box) && !IsAboveMaxY(entry, box)))
                {
                    return false;
                }
            }

            // the boxes laid out again before in what moves were laid out where it was (see TryPatch)
            List<(int Index, RenderCommand[] After)>? shifted = null;

            for (var index = 0; _isFrameLayout && index < _relayouts.Count; index++)
            {
                var (other, _, after) = _relayouts[index];

                if (other.Contains(root) || grown.Contains(other) || other == body || other == documentElement)
                {
                    return false;
                }

                if (moves.Any(moved => moved.Contains(other)))
                {
                    var movedAfter = new RenderCommand[after.Count];

                    for (var command = 0; command < after.Count; command++)
                    {
                        if (MoveCommand(after[command], deltaY) is not { } movedCommand)
                        {
                            return false;
                        }

                        movedAfter[command] = movedCommand;
                    }

                    (shifted ??= []).Add((index, movedAfter));
                }
            }

            // from here on nothing fails
            if (_isFrameLayout)
            {
                // where the commands of the boxes are in the frame's display list
                _moves.AddRange(moves.Select(element => (element, deltaY,
                    _relayouts.FirstOrDefault(relayout => relayout.Root == element) is { Root: not null } relayout ? relayout.Before :
                    _ranges.TryGetValue(element, out var range) ? range : ((RenderCommand First, int Count)?)null)));
                _grown.AddRange(grown.Append(body).Append(documentElement).Select(element => (element, deltaY)));
            }

            if (shifted is not null)
            {
                var replaced = new Dictionary<RenderCommand, RenderCommand>(ReferenceEqualityComparer.Instance);

                foreach (var (index, after) in shifted)
                {
                    var relayout = _relayouts[index];

                    for (var command = 0; command < after.Length; command++)
                    {
                        replaced[relayout.After[command]] = after[command];
                    }

                    _relayouts[index] = relayout with { After = after };
                }

                Remap(replaced);
            }

            foreach (var moved in moves)
            {
                Move(moved, deltaY, isMovedRoot: true);
            }

            foreach (var element in grown)
            {
                SetMetrics(element, _metrics[element] with { BorderBoxHeight = _metrics[element].BorderBoxHeight + deltaY });
                GrowEntries(element);
            }

            SetMetrics(body, bodyBox with { BorderBoxHeight = bodyBox.BorderBoxHeight + deltaY });
            SetMetrics(documentElement, rootBox with { OwnBox = rootOwnBox with { Height = rootOwnBox.Height + deltaY } });
            GrowEntries(body);
            _canvas = _canvas is { } canvas ? canvas with { ContentBottom = canvas.ContentBottom + deltaY } : null;

            _canvasGrew |= _isFrameLayout && _canvas is not null;

            return true;

            void GrowEntries(IElement element)
            {
                if (_entries.TryGetValue(element, out var entry) && entry.Result is { } result)
                {
                    _entries[element] = entry with { Result = result with { CursorY = result.CursorY + deltaY } };
                }

                if (_containers.TryGetValue(element, out var container) && !float.IsNaN(container.PaddingBoxHeight))
                {
                    _containers[element] = container with { PaddingBoxHeight = container.PaddingBoxHeight + deltaY };
                }
            }

            // a layout stopping at some height (see NoteCutOff) would have left out what moves below it
            bool IsAboveMaxY(LayoutEntry entry, ElementLayoutMetrics box) =>
                entry.MaxY >= float.MaxValue || box.BorderBoxY + box.BorderBoxHeight + Math.Max(0f, deltaY) <= entry.MaxY;
        }

        /// <summary>
        /// Collects the children of a flow after one of its blocks, if all of them are blocks
        /// of the flow (with in-flow entries, see <see cref="IsInFlowEntry"/>) whose subtrees only
        /// have boxes that move with them, or boxes that are not rendered, or white space.
        /// </summary>
        private bool TryCollectFollowing(ElementRenderNode parentNode, IElement current, List<IElement> moves)
        {
            var children = parentNode.Children;
            var found = false;

            foreach (var child in children)
            {
                if (!found)
                {
                    found = child is ElementRenderNode { Ref: var element } && element == current;
                    continue;
                }

                switch (child)
                {
                    case TextRenderNode text when string.IsNullOrWhiteSpace(text.Ref.Data) && CollapsesWhiteSpace(parentNode):
                        break;
                    case ElementRenderNode element when !GeneratesBoxes(element):
                        if (_context.StyleMapCache.TryGetValue(element.Ref, out var hidden) && hidden.GetValueOrDefault("display")?.Trim() == "contents")
                        {
                            return false;
                        }

                        break;
                    case ElementRenderNode element:
                        if (!_context.StyleMapCache.TryGetValue(element.Ref, out var styleMap) || IsFloated(styleMap) || IsOutOfFlowPositioned(styleMap) ||
                            ClassifyFlowChild(element, _context) != FlowChildKind.Block || !_entries.TryGetValue(element.Ref, out var entry) || !entry.IsInFlow ||
                            !MovesAlone(element.Ref))
                        {
                            return false;
                        }

                        moves.Add(element.Ref);
                        break;
                    default:
                        return false;
                }
            }

            return found;

            bool CollapsesWhiteSpace(ElementRenderNode node) =>
                !_context.StyleMapCache.TryGetValue(node.Ref, out var parentStyle) ||
                (parentStyle.GetValueOrDefault("white-space")?.Trim() ?? "normal") is "normal" or "nowrap";
        }

        // if the subtree paints in its own range of commands, at a place that depends on nothing outside it
        private bool MovesAlone(IElement element)
        {
            var pending = new Stack<IElement>();
            pending.Push(element);

            while (pending.TryPop(out var current))
            {
                if (_context.StyleMapCache.TryGetValue(current, out var styleMap) && (PaintsAboveFlow(styleMap) || IsStackingContextInFlow(styleMap) || IsStickyPositioned(styleMap)))
                {
                    return false;
                }

                if (_stickies.ContainsKey(current) || _context.Subframes.ContainsKey(current) || !_pass.Nodes.TryGetValue(current, out var node))
                {
                    // what is not rendered moves nothing
                    if (_metrics.ContainsKey(current) || _stickies.ContainsKey(current) || _context.Subframes.ContainsKey(current))
                    {
                        return false;
                    }

                    continue;
                }

                foreach (var child in node.Children)
                {
                    if (child is ElementRenderNode childElement)
                    {
                        pending.Push(childElement.Ref);
                    }
                }
            }

            return true;
        }

        // Moves what the layout recorded of a subtree: its boxes, where its layouts start and what
        // they leave. Where the root of what moves started from is its parent's, which stays, as
        // is the containing block of positioned boxes unless a box of the subtree is that block.
        private void Move(IElement element, float deltaY, bool isMovedRoot, bool hasContainingBlock = false)
        {
            if (_metrics.TryGetValue(element, out var box))
            {
                SetMetrics(element, box with
                {
                    BorderBoxY = box.BorderBoxY + deltaY,
                    Fragments = box.Fragments is { } fragments ? fragments.Select(fragment => fragment with { Y = fragment.Y + deltaY }).ToArray() : null,
                });
            }

            if (_entries.TryGetValue(element, out var entry))
            {
                _entries[element] = entry with
                {
                    ContainingY = isMovedRoot ? entry.ContainingY : entry.ContainingY + deltaY,
                    CursorY = entry.CursorY + deltaY,
                    PositionedContainingY = hasContainingBlock ? entry.PositionedContainingY + deltaY : entry.PositionedContainingY,
                    Result = entry.Result is { } result ? result with { CursorY = result.CursorY + deltaY } : null,
                };
            }

            hasContainingBlock |= _context.StyleMapCache.TryGetValue(element, out var styleMap) && ActsAsContainingBlock(styleMap, 0f);

            if (_containers.TryGetValue(element, out var container))
            {
                _containers[element] = container with
                {
                    ContentY = container.ContentY + deltaY,
                    PositionedContainingY = hasContainingBlock ? container.PositionedContainingY + deltaY : container.PositionedContainingY,
                };
            }

            if (_pass.Nodes.TryGetValue(element, out var node))
            {
                foreach (var child in node.Children)
                {
                    if (child is ElementRenderNode childElement)
                    {
                        Move(childElement.Ref, deltaY, isMovedRoot: false, hasContainingBlock);
                    }
                }
            }
        }

        private void SetMetrics(IElement element, ElementLayoutMetrics metrics)
        {
            _metrics[element] = metrics;

            if (!ReferenceEquals(_pageMetrics, _metrics))
            {
                _pageMetrics[element] = ToPage(metrics);
            }
        }

        private static bool HasFloats(IRenderNode node)
        {
            foreach (var child in node.Children)
            {
                if (child is ElementRenderNode element && ((element.ComputedStyle is { } style && GetFloatOf(style) is "left" or "right") || HasFloats(element)))
                {
                    return true;
                }
            }

            return false;

            static string? GetFloatOf(ICssStyleDeclaration style) => style.GetPropertyValue("float")?.Trim().ToLowerInvariant();
        }

        // a block as tall as its content, painting nothing but (where it may) its background color, which grows with it
        private static bool GrowsWithContent(Dictionary<string, string> styleMap, bool mustBeTransparent, bool allowsFlex = false) =>
            FollowsContent(styleMap, allowsFlex) && !PaintsAboveFlow(styleMap) && !IsStackingContextInFlow(styleMap) && !IsStickyPositioned(styleMap) &&
            (!mustBeTransparent || IsTransparent(styleMap)) && IsNone(styleMap.GetValueOrDefault("border-top-style")) &&
            IsNone(styleMap.GetValueOrDefault("mask-image")) && IsNone(styleMap.GetValueOrDefault("clip-path"));

        private static bool IsTransparent(Dictionary<string, string> styleMap) =>
            ParseColor(styleMap.GetValueOrDefault("background-color"), RenderColor.Transparent).A == 0;

        /// <summary>
        /// Moves the commands of the boxes moved since the frame, and grows the paint anchors of the
        /// boxes grown around them (see <see cref="TryMoveFollowing"/>).
        /// </summary>
        private bool TryApplyMoves(DisplayList displayList)
        {
            if (_moves.Count == 0 && _grown.Count == 0 && !_canvasGrew)
            {
                return true;
            }

            var commands = displayList.Commands;
            var indexes = new Dictionary<RenderCommand, int>(commands.Count, ReferenceEqualityComparer.Instance);

            for (var index = 0; index < commands.Count; index++)
            {
                indexes.TryAdd(commands[index], index);
            }

            var replaced = new Dictionary<RenderCommand, RenderCommand>(ReferenceEqualityComparer.Instance);

            foreach (var (_, deltaY, movedRange) in _moves)
            {
                if (movedRange is not { } range)
                {
                    continue;
                }

                if (!indexes.TryGetValue(range.First, out var start) || start + range.Count > commands.Count)
                {
                    return false;
                }

                var moved = new RenderCommand[range.Count];

                for (var index = 0; index < range.Count; index++)
                {
                    var command = commands[start + index];

                    if (MoveCommand(command, deltaY) is not { } movedCommand)
                    {
                        return false;
                    }

                    moved[index] = movedCommand;

                    if (!ReferenceEquals(command, movedCommand))
                    {
                        replaced[command] = movedCommand;
                    }
                }

                displayList.ReplaceRange(start, range.Count, moved);
            }

            // the paint anchors of the boxes grown (a box may paint in more than one fragment)
            if (_grown.Count > 0)
            {
                var growth = new Dictionary<IElement, float>(ReferenceEqualityComparer.Instance);

                foreach (var (element, deltaY) in _grown)
                {
                    growth[element] = growth.GetValueOrDefault(element) + deltaY;
                }

                for (var index = 0; index < commands.Count; index++)
                {
                    if (commands[index] is PaintAnchorCommand anchor && growth.TryGetValue(anchor.Element, out var deltaY))
                    {
                        var grownAnchor = anchor with { BorderBox = anchor.BorderBox with { Height = anchor.BorderBox.Height + deltaY } };
                        displayList.ReplaceRange(index, 1, [grownAnchor]);
                        replaced[anchor] = grownAnchor;
                    }
                }
            }

            Remap(replaced);

            if (_canvasGrew && _canvas is { } canvas)
            {
                var start = canvas.Commands.Length > 0 ? IndexOf(displayList, canvas.Commands[0]) : 0;

                if (start < 0)
                {
                    return false;
                }

                var buffer = new DisplayList();
                PaintBoxBackground(buffer, canvas.StyleMap, canvas.Box, 0f, -canvas.ScrollOffsetY, canvas.Width, Math.Max(canvas.MinHeight, canvas.ContentBottom), default, default);

                if (canvas.Commands.Length > 0)
                {
                    displayList.ReplaceRange(start, canvas.Commands.Length, buffer.Commands);
                }

                _canvas = canvas with { Commands = [.. buffer.Commands] };
            }

            _moves.Clear();
            _grown.Clear();
            _canvasGrew = false;
            return true;
        }

        // Points what knows where commands are in the display list to the commands replacing them.
        private void Remap(Dictionary<RenderCommand, RenderCommand> replaced)
        {
            if (replaced.Count == 0)
            {
                return;
            }

            foreach (var (element, range) in _ranges.ToList())
            {
                if (replaced.TryGetValue(range.First, out var first))
                {
                    _ranges[element] = (first, range.Count);
                }
            }

            foreach (var (element, layer) in _layers.ToList())
            {
                _layers[element] = Remap(layer);
            }

            _bodyFlow = _bodyFlow is { } flow ? Remap(flow) : null;

            for (var index = 0; index < _relayouts.Count; index++)
            {
                if (_relayouts[index].Before is { } before && replaced.TryGetValue(before.First, out var first))
                {
                    _relayouts[index] = _relayouts[index] with { Before = (first, before.Count) };
                }
            }

            RenderCommand Replaced(RenderCommand command) => replaced.TryGetValue(command, out var moved) ? moved : command;

            PaintLayer Remap(PaintLayer layer) => layer with
            {
                Raised = layer.Raised.Select(child => replaced.TryGetValue(child.First, out var first) ? child with { First = first } : child).ToList(),
                End = Replaced(layer.End),
            };
        }

        /// <summary>
        /// Keeps the ranges of the boxes around a block laid out again true to the display list:
        /// they hold its commands, which may be more or fewer now, and may start with them.
        /// </summary>
        /// <param name="root">The block laid out again.</param>
        /// <param name="before">The range of its commands before.</param>
        /// <param name="count">How many commands it has now.</param>
        /// <param name="displayList">The display list, with its commands replaced.</param>
        /// <param name="start">Where its commands start in it.</param>
        private void UpdateEnclosingRanges(IElement root, (RenderCommand First, int Count) before, int count, DisplayList displayList, int start)
        {
            for (var ancestor = root.ParentElement; ancestor is not null; ancestor = ancestor.ParentElement)
            {
                if (!_ranges.TryGetValue(ancestor, out var range))
                {
                    continue;
                }

                var newCount = range.Count - before.Count + count;

                if (newCount <= 0 || start >= displayList.Commands.Count)
                {
                    _ranges.Remove(ancestor);
                }
                else
                {
                    _ranges[ancestor] = (ReferenceEquals(range.First, before.First) ? displayList.Commands[start] : range.First, newCount);
                }
            }
        }

        /// <summary>A command painting the same, moved down by <paramref name="deltaY"/>, or null if it can't be moved.</summary>
        private static RenderCommand? MoveCommand(RenderCommand command, float deltaY)
        {
            return command switch
            {
                FillRectCommand fill => fill with { Rect = Move(fill.Rect), PaintArea = fill.PaintArea is { } area ? Move(area) : null },
                StrokeRoundedRectCommand stroke => stroke with { Rect = Move(stroke.Rect) },
                DrawBorderImageCommand borderImage => borderImage with { Area = Move(borderImage.Area) },
                DrawBackdropFilterCommand backdrop => backdrop with { Rect = Move(backdrop.Rect) },
                PushMaskCommand mask => mask with { Layers = mask.Layers.Select(layer => layer with { Area = Move(layer.Area), PaintArea = Move(layer.PaintArea) }).ToArray(), Text = mask.Text?.Select(text => text with { Y = text.Y + deltaY }).ToArray() },
                FillRingCommand ring => ring with { Outer = Move(ring.Outer), Inner = Move(ring.Inner) },
                DrawBoxShadowCommand shadow => shadow with { BorderBoxRect = Move(shadow.BorderBoxRect) },
                PushClipCommand clip => clip with { Rect = Move(clip.Rect) },
                PushClipShapeCommand { Shape: var shape } clipShape => MoveShape(shape) is { } movedShape ? clipShape with { Shape = movedShape } : null,
                // the content inside moves with it: T(dy) · M · T(-dy)
                PushTransformCommand transform => transform with
                {
                    Transform = RenderTransform2D.Multiply(RenderTransform2D.Translate(0f, deltaY), RenderTransform2D.Multiply(transform.Transform, RenderTransform2D.Translate(0f, -deltaY))),
                },
                DrawTextCommand text => text with { Y = text.Y + deltaY },
                DrawTextShadowCommand textShadow => textShadow with { Y = textShadow.Y + deltaY },
                DrawImageCommand image => image with { Rect = Move(image.Rect) },
                PushTextFragmentCommand fragment => fragment with { Fragment = fragment.Fragment.MovedBy(deltaY) },
                PaintAnchorCommand anchor => anchor with { BorderBox = Move(anchor.BorderBox) },
                PopMaskCommand or PopClipCommand or PopTransformCommand or PushFilterCommand or PopFilterCommand or PushOpacityCommand or PopOpacityCommand or
                    PushBlendModeCommand or PopBlendModeCommand or PopTextFragmentCommand or PaintAnchorEndCommand => command,
                // painted in the viewport, or a frame placed by its own layout
                _ => null,
            };

            RenderRect Move(RenderRect rect) => rect with { Y = rect.Y + deltaY };

            RenderClipShape? MoveShape(RenderClipShape shape) => shape switch
            {
                RenderClipCircle circle => circle with { CenterY = circle.CenterY + deltaY },
                RenderClipEllipse ellipse => ellipse with { CenterY = ellipse.CenterY + deltaY },
                RenderClipInset inset => inset with { Rect = Move(inset.Rect) },
                RenderClipPolygon polygon => polygon with { Points = polygon.Points.Select(point => (point.X, point.Y + deltaY)).ToArray() },
                _ => null,
            };
        }
    }
}
