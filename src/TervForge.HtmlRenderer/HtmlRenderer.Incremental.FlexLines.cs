namespace TervForge.HtmlRenderer;

using System.Linq;
using TervForge.HtmlRenderer.CssParser.RenderTree;
using TervForge.HtmlRenderer.HtmlParser.Dom;

/// <summary>
/// Laying out again one line of a flex row whose item only wants another height. Text changing
/// in a card of a wrapping row of cards changes the height the card would like, which the row
/// reads to size the card's line: the row (with all its cards) was laid out again for it. The
/// other lines read nothing of that item, so they keep their layout: the line is stretched to
/// its new height (its stretched items laid out again with it), the lines after it move by as
/// much as it grew, and the row grows with them (see <see cref="LayoutSnapshot.TryMoveFollowing"/>).
/// </summary>
public sealed partial class HtmlRenderer
{
    internal sealed partial class LayoutSnapshot
    {
        /// <summary>
        /// An item of a line laid out again across another size: its item layout with that size,
        /// and how much taller its box gets.
        /// </summary>
        private sealed record FlexLineChange(ItemLayout Item, float HeightDelta);

        /// <summary>
        /// What a changed item does to its line: its own change, the other items of the line
        /// stretched anew, and, if the line got taller or shorter, the items of the lines after it
        /// and the container, which move and grow by <paramref name="LineDelta"/>.
        /// </summary>
        private sealed record FlexLinePlan(
            FlexLineChange Own,
            List<(IElement Element, FlexLineChange Change)> Restretched,
            IElement Container,
            List<IElement> Following,
            float LineDelta);

        // how far apart two positions or sizes of the same line may be (they are sums of floats)
        private const float LineTolerance = 0.01f;

        /// <summary>
        /// Plans how the line of a flex item of a row is laid out again when the item would like
        /// another height and the container reads nothing else of it differently (but its
        /// automatic minimum width, which a line that is not shrunk does not look at): as long as
        /// the line's items are stretched or at its start, and the container is as tall as its
        /// lines, a block of its flow that paints nothing of its own. <c>changed</c> is what the
        /// container reads of the item now (see <see cref="LooksTheSameToContainer"/>).
        /// </summary>
        private bool TryPlanFlexLine(IElement root, ItemLayout item, ElementLayoutMetrics laidOutBefore, FlexItemContribution changed, out FlexLinePlan? plan)
        {
            plan = null;
            var estimate = changed.EstimatedCrossSize;

            if (item.Flex is not { } flex || !item.IsRowDirection || item.Grid is not null || !float.IsNaN(item.DeferredMainSize) ||
                flex.Info.HasDeferredMainSize || flex.Info.HasDefiniteCrossSize || float.IsNaN(flex.EstimatedCrossSize) || float.IsNaN(estimate) ||
                root.ParentElement is not { } container || !_pass.Nodes.TryGetValue(container, out var containerNode) ||
                !_context.StyleMapCache.TryGetValue(container, out var containerStyle) || !IsFlexContainer(containerStyle) ||
                GetFlexWrap(containerStyle) is not ("wrap" or "nowrap") || !FollowsContent(containerStyle, allowsFlex: true))
            {
                return false;
            }

            var alignItems = GetAlignItems(containerStyle);
            var items = new List<(IElement Element, LayoutEntry Entry, ItemLayout Item, FlexItemContribution Flex, bool IsStretched, float LineTop)>();

            foreach (var child in containerNode.Children)
            {
                switch (child)
                {
                    case TextRenderNode text when string.IsNullOrWhiteSpace(GetTextRunData(text.Ref)):
                        break;
                    case ElementRenderNode element when !GeneratesBoxes(element):
                        if (!_context.StyleMapCache.TryGetValue(element.Ref, out var hidden) || hidden.GetValueOrDefault("display")?.Trim() == "contents")
                        {
                            return false;
                        }

                        break;
                    // all items are known to have been laid out as items on their own, from the top of their line
                    case ElementRenderNode element when _entries.TryGetValue(element.Ref, out var entry) && entry.Item is { IsRowDirection: true, Grid: null, Flex: { } itemFlex } itemLayout &&
                        float.IsNaN(itemLayout.DeferredMainSize) && !itemFlex.Info.HasDeferredMainSize &&
                        !float.IsNaN(itemFlex.Info.CrossMarginStart) && !float.IsNaN(itemFlex.Info.CrossMarginEnd):
                        var alignment = string.Equals(itemFlex.Info.AlignSelf, "auto", StringComparison.OrdinalIgnoreCase) ? alignItems : itemFlex.Info.AlignSelf;

                        if (alignment is not ("stretch" or "flex-start"))
                        {
                            return false;
                        }

                        items.Add((element.Ref, entry, itemLayout, itemFlex, alignment == "stretch" && !itemFlex.Info.HasDefiniteCrossSize,
                            entry.ContainingY - itemLayout.UsedMargins.Top));
                        break;
                    default:
                        return false;
                }
            }

            var own = items.FindIndex(candidate => candidate.Element == root);

            if (own < 0)
            {
                return false;
            }

            var lineTop = items[own].LineTop;
            var line = items.Where(candidate => Math.Abs(candidate.LineTop - lineTop) <= LineTolerance).ToList();

            // a minimum main size that clamps neither the hypothetical main size (by which the items
            // are broken into lines) nor, in a line whose items only grew, a target main size, is not
            // read by the container (CSS Flexbox §9.3, §9.7)
            if (changed.Info.MinMainSize != flex.Info.MinMainSize &&
                (Math.Max(changed.Info.MinMainSize, flex.Info.MinMainSize) > Math.Min(flex.Info.MaxMainSize, flex.Info.BaseMainSize) ||
                line.Any(candidate => candidate.Flex.FinalMainSize < candidate.Flex.Info.HypotheticalMainSize - LineTolerance)))
            {
                return false;
            }

            var oldLineSize = line.Max(candidate => LineCrossSize(candidate.Flex, candidate.Flex.EstimatedCrossSize));
            var newLineSize = line.Max(candidate => LineCrossSize(candidate.Flex, candidate.Element == root ? estimate : candidate.Flex.EstimatedCrossSize));

            // the line was as tall as its items make it (it got no share of free space)
            if (newLineSize <= 0f || line.Any(candidate => candidate.IsStretched && (candidate.Element == root ? laidOutBefore : _metrics.GetValueOrDefault(candidate.Element)) is var box &&
                Math.Abs(box.BorderBoxHeight + candidate.Flex.Info.CrossMargins - oldLineSize) > LineTolerance))
            {
                return false;
            }

            var isStretched = items[own].IsStretched;
            var oldOwnSize = isStretched ? oldLineSize - flex.Info.CrossMargins : Math.Max(flex.Info.CrossSize, flex.EstimatedCrossSize);
            var newOwnSize = isStretched ? newLineSize - flex.Info.CrossMargins : Math.Max(flex.Info.CrossSize, estimate);
            var ownDelta = newOwnSize - oldOwnSize;

            if (Math.Abs(laidOutBefore.BorderBoxHeight - oldOwnSize) > LineTolerance || item.CrossSize is not { } ownCross || ownCross + ownDelta < 0f)
            {
                return false;
            }

            var ownChange = new FlexLineChange(item with { CrossSize = ownCross + ownDelta, Flex = changed }, ownDelta);
            var lineDelta = newLineSize - oldLineSize;

            if (lineDelta == 0f)
            {
                plan = new FlexLinePlan(ownChange, [], container, [], 0f);
                return true;
            }

            var restretched = new List<(IElement Element, FlexLineChange Change)>();

            foreach (var candidate in line)
            {
                if (candidate.Element != root && candidate.IsStretched)
                {
                    if (candidate.Item.CrossSize is not { } cross || cross + lineDelta < 0f)
                    {
                        return false;
                    }

                    restretched.Add((candidate.Element, new FlexLineChange(candidate.Item with { CrossSize = cross + lineDelta }, lineDelta)));
                }
            }

            var following = items.Where(candidate => candidate.LineTop > lineTop + LineTolerance).Select(candidate => candidate.Element).ToList();

            // the container grows with its lines, and nothing placed against it depends on its height
            if (!_entries.TryGetValue(container, out var containerEntry) || !containerEntry.IsInFlow || containerEntry.Item is not null ||
                containerEntry.Result is not { LeftNoFloats: true } || !_metrics.TryGetValue(container, out var containerBox) || containerBox.OwnBox is not null ||
                containerBox.BorderBoxHeight + lineDelta <= 0f || !GrowsWithContent(containerStyle, mustBeTransparent: true, allowsFlex: true) ||
                (containerEntry.MaxY < float.MaxValue && containerBox.BorderBoxY + containerBox.BorderBoxHeight + Math.Max(0f, lineDelta) > containerEntry.MaxY) ||
                _stickies.Count > 0 || _entries.Values.Any(other => other.DeferContainer == container) ||
                _relayouts.Any(relayout => container.Contains(relayout.Root)) ||
                (_isFrameLayout && (_appended.Count > 0 || _moves.Count > 0 || _grown.Count > 0)))
            {
                return false;
            }

            foreach (var moved in following)
            {
                if (!MovesAlone(moved) || (_isFrameLayout && _metrics.ContainsKey(moved) && !_ranges.ContainsKey(moved)))
                {
                    return false;
                }
            }

            plan = new FlexLinePlan(ownChange, restretched, container, following, lineDelta);
            return true;

            // what an item takes of its line's height (CSS Flexbox §9.4), as LayoutFlexContainer has it
            static float LineCrossSize(FlexItemContribution contribution, float crossSize) =>
                contribution.Info.CrossMargins + (contribution.Info.HasDefiniteCrossSize ? contribution.Info.CrossSize : Math.Max(contribution.Info.CrossSize, crossSize));
        }

        /// <summary>
        /// Lays out the rest of a line whose item was laid out again (see <see cref="TryPlanFlexLine"/>):
        /// its other stretched items across the line's new height, then moves the lines after it
        /// and the boxes after the container, and grows the container.
        /// </summary>
        /// <returns>True if all of it was done, false if a full layout is needed (some of it may be done).</returns>
        private bool TryCompleteFlexLine(IWindow window, FlexLinePlan plan)
        {
            if (plan.LineDelta == 0f)
            {
                return true;
            }

            foreach (var (element, change) in plan.Restretched)
            {
                if (!TryLayOutAgain(window, element, out _, change))
                {
                    return false;
                }
            }

            // the container is a block of its flow that only got taller (or shorter)
            if (!TryMoveFollowing(plan.Container, plan.LineDelta))
            {
                return false;
            }

            var deltaY = plan.LineDelta;

            foreach (var moved in plan.Following)
            {
                if (_isFrameLayout)
                {
                    _moves.Add((moved, deltaY, _ranges.TryGetValue(moved, out var range) ? range : null));
                }

                // an item starts where it is, not from where its container's content starts
                Move(moved, deltaY, isMovedRoot: false);
            }

            var container = plan.Container;
            SetMetrics(container, _metrics[container] with { BorderBoxHeight = _metrics[container].BorderBoxHeight + deltaY });

            if (_entries.TryGetValue(container, out var entry) && entry.Result is { } result)
            {
                _entries[container] = entry with { Result = result with { CursorY = result.CursorY + deltaY } };
            }

            if (_containers.TryGetValue(container, out var block))
            {
                _containers[container] = block with { PaddingBoxHeight = block.PaddingBoxHeight + deltaY };
            }

            if (_isFrameLayout)
            {
                _grown.Add((container, deltaY));
            }

            return true;
        }
    }
}
