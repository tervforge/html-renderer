namespace TervForge.HtmlRenderer;

using System.Linq;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.CssParser.RenderTree;
using TervForge.HtmlRenderer.HtmlParser.Dom;

public sealed partial class HtmlRenderer
{
    /// <summary>
    /// The style maps of the elements of a document as an earlier layout created them (before the
    /// transitions and animations running were added, see <see cref="CompleteStyleMap"/>), which a
    /// later layout of the same document in the same viewport takes for the elements whose
    /// computed style cannot have changed since: those outside of the subtrees the changes of the
    /// DOM and the states styled anew (e.g. hover) reach (see <see cref="LayoutSnapshot.CreateStyleReuse"/>).
    /// A map taken is copied, so the maps kept are never changed.
    /// </summary>
    internal sealed class StyleReuse
    {
        private readonly IReadOnlyDictionary<IElement, StyleMap> _maps;
        private readonly HashSet<IElement> _restyledSubtrees;
        // the elements that got or lost children, whose other children may be taken
        private readonly HashSet<IElement> _extended;
        // whether an element's subtree is in none of the subtrees restyled, by element
        private readonly Dictionary<IElement, bool> _isUntouched = new(ReferenceEqualityComparer.Instance);
        private readonly List<IElement> _chain = [];
        private readonly object _lock = new();
        private bool _isClosed;

        private readonly RenderTreeRecord? _tree;

        public StyleReuse(IReadOnlyDictionary<IElement, StyleMap> maps, HashSet<IElement> restyledSubtrees, HashSet<IElement> extended, RenderTreeRecord? tree)
        {
            _maps = maps;
            _restyledSubtrees = restyledSubtrees;
            _extended = extended;
            _tree = tree;
        }

        /// <summary>How many nodes of the render tree were taken as they were (see <see cref="TryRebuild"/>).</summary>
        public int NodesTaken { get; private set; }

        /// <summary>
        /// Whether at most a quarter of the elements of the earlier tree would be rendered anew:
        /// past that, styling the whole page on all cores is faster than styling those subtrees on one.
        /// </summary>
        private bool IsMostlyTaken(RenderTreeRecord tree)
        {
            var total = 0;
            var renewed = 0;
            var pending = new Stack<(ElementRenderNode Node, bool IsRenewed)>();
            pending.Push((tree.Root, false));

            while (pending.Count > 0)
            {
                var (node, isRenewed) = pending.Pop();
                total++;
                if (isRenewed)
                {
                    renewed++;
                }

                foreach (var child in tree.Children[node])
                {
                    if (child is ElementRenderNode element)
                    {
                        pending.Push((element, isRenewed || (element.Ref is not IPseudoElement && !IsTaken(element.Ref))));
                    }
                }
            }

            // what an element got is not in the earlier tree
            foreach (var element in _restyledSubtrees)
            {
                if (!_maps.ContainsKey(element) && element.ParentElement is { } parent && _extended.Contains(parent) && IsTaken(parent))
                {
                    var added = element.DescendantsAndSelf<IElement>().Count();
                    total += added;
                    renewed += added;
                }
            }

            return renewed * 4 <= total;
        }

        /// <summary>
        /// Builds the render tree of the document from the one of the earlier layout: the nodes of
        /// the elements whose styles cannot have changed are taken with their styles, the others
        /// are rendered anew with their subtrees below the node of their parent. Null without a
        /// tree of the earlier layout, or if the root element changed.
        /// </summary>
        public ElementRenderNode? TryRebuild(IDocument document, IWindow window, IStyleCollection styles)
        {
            // what is rendered anew is styled on one thread, all of the page is styled on all
            // cores at once (see RenderTreeBuilder.ComputeExplicitStyles)
            if (_tree is not { } tree || !ReferenceEquals(tree.Root.Ref, document.DocumentElement) || !IsTaken(tree.Root.Ref) ||
                (document.Body is { } body && !IsTaken(body)))
            {
                return null;
            }

            if (!IsMostlyTaken(tree))
            {
                // the few maps left to take would not pay for looking them up
                Close();
                return null;
            }

            return Take(tree.Root, parent: null);

            ElementRenderNode Take(ElementRenderNode previous, ElementRenderNode? parent)
            {
                var children = new List<IRenderNode>();
                var node = new ElementRenderNode(previous.Ref, parent, children, previous.SpecifiedStyle, previous.ComputedStyle);
                NodesTaken++;

                if (_extended.Contains(previous.Ref))
                {
                    TakeExtended(tree.Children[previous], node, children);
                    return node;
                }

                foreach (var child in tree.Children[previous])
                {
                    children.Add(child switch
                    {
                        TextRenderNode text => new TextRenderNode((IText)text.Ref, node),
                        // the pseudo-elements are styled with their element, which is taken
                        ElementRenderNode { Ref: IPseudoElement } pseudo => Take(pseudo, node),
                        ElementRenderNode element when IsTaken(element.Ref) => Take(element, node),
                        ElementRenderNode element => window.RenderPartial(element.Ref, node, styles),
                        _ => throw new InvalidOperationException("A render node of an unknown kind."),
                    });
                }

                return node;
            }

            // the children of an element that got or lost some, as it has them now
            void TakeExtended(IRenderNode[] previous, ElementRenderNode node, List<IRenderNode> children)
            {
                var known = previous.OfType<ElementRenderNode>().ToDictionary(static child => child.Ref, ReferenceEqualityComparer.Instance);
                children.AddRange(known.Values.Where(static child => child.Ref is IPseudoElement { PseudoName: "before" }).Select(child => Take(child, node)));

                foreach (var child in node.Ref.ChildNodes)
                {
                    if (child is IText text)
                    {
                        children.Add(new TextRenderNode(text, node));
                    }
                    else if (child is IElement element)
                    {
                        children.Add(known.TryGetValue(element, out var taken) && IsTaken(element) ? Take(taken, node) : window.RenderPartial(element, node, styles));
                    }
                }

                children.AddRange(known.Values.Where(static child => child.Ref is IPseudoElement { PseudoName: "after" }).Select(child => Take(child, node)));
            }
        }

        // a shadow host is rendered with its shadow tree (and what it slots), whose changes
        // nobody watches here
        private bool IsTaken(IElement element) => element.ShadowRoot is null && IsUntouched(element);

        /// <summary>How many maps were taken, for the metrics.</summary>
        public int Taken { get; private set; }

        /// <summary>
        /// Gets the element's map as created before, if its computed style is the same as then, to
        /// be copied before it is changed.
        /// </summary>
        public StyleMap? TryTake(IElement element)
        {
            lock (_lock)
            {
                // a shadow host and what it slots are styled by the rules of its shadow tree, whose
                // changes nobody watches here
                if (_isClosed || element is IPseudoElement || element.ShadowRoot is not null ||
                    element.ParentElement?.ShadowRoot is not null || !_maps.TryGetValue(element, out var map) ||
                    !IsUntouched(element))
                {
                    return null;
                }

                // a map changed in place since without a copy kept (see StyleMap.PreserveKept)
                // is created anew from the computed style
                if (!map.IsAsKept)
                {
                    return null;
                }

                Taken++;
                return map;
            }
        }

        /// <summary>
        /// Takes nothing any more: the layout the maps were for is done, and what changes after it
        /// is styled anew (e.g. by <see cref="LayoutSnapshot.TryUpdate"/>).
        /// </summary>
        public void Close()
        {
            lock (_lock)
            {
                _isClosed = true;
            }
        }

        private bool IsUntouched(IElement element)
        {
            _chain.Clear();
            var isUntouched = true;

            for (IElement? current = element; ; current = current.ParentElement)
            {
                if (current is null)
                {
                    // the top of the chain is the root of the document; that of a shadow tree (or
                    // a detached subtree) is styled anew, as its rules are looked at elsewhere
                    var top = _chain[^1];
                    isUntouched = top.Parent is IDocument;
                    break;
                }

                if (_isUntouched.TryGetValue(current, out var known))
                {
                    isUntouched = known;
                    break;
                }

                if (_restyledSubtrees.Contains(current))
                {
                    isUntouched = false;
                    _chain.Add(current);
                    break;
                }

                _chain.Add(current);
            }

            foreach (var link in _chain)
            {
                _isUntouched[link] = isUntouched;
            }

            return isUntouched;
        }
    }

    /// <summary>
    /// The render tree of a layout as AngleSharp.Css built it, before the layout changed the
    /// children of its nodes (e.g. by the anonymous boxes of tables or the generated content),
    /// for a later layout to take its nodes (see <see cref="StyleReuse.TryRebuild"/>). Its
    /// children are those of the DOM (and the pseudo-elements of the element), in its order.
    /// </summary>
    internal sealed class RenderTreeRecord
    {
        private RenderTreeRecord(ElementRenderNode root, Dictionary<ElementRenderNode, IRenderNode[]> children)
        {
            Root = root;
            Children = children;
        }

        public ElementRenderNode Root { get; }

        public Dictionary<ElementRenderNode, IRenderNode[]> Children { get; }

        /// <summary>Gets the record of the tree, if it is one of the document element of the kinds of nodes known.</summary>
        public static RenderTreeRecord? Capture(IRenderNode tree)
        {
            if (tree is not ElementRenderNode { Parent: null } root || root.Ref.Owner?.DocumentElement != root.Ref)
            {
                return null;
            }

            var children = new Dictionary<ElementRenderNode, IRenderNode[]>(ReferenceEqualityComparer.Instance);
            var pending = new Stack<ElementRenderNode>();
            pending.Push(root);

            while (pending.TryPop(out var node))
            {
                var nodes = node.Children.ToArray();
                children[node] = nodes;

                foreach (var child in nodes)
                {
                    switch (child)
                    {
                        case ElementRenderNode element:
                            pending.Push(element);
                            break;
                        case TextRenderNode { Ref: IText }:
                            break;
                        default:
                            return null;
                    }
                }
            }

            return new RenderTreeRecord(root, children);
        }
    }

    /// <summary>
    /// The map of the element's kind (see <see cref="StyleSharing"/>), if one was kept: the kept
    /// map itself when the element's map is kept as created and completed on a copy (see
    /// <see cref="KeepCreatedStyleMap"/>), since neither changes it, else a copy to complete.
    /// </summary>
    private static StyleMap? TakeSharedStyleMap(LayoutContext context, IElement element) =>
        context.CreatedStyleMaps is not null && element is not IPseudoElement
            ? context.StyleSharing?.TryGetTemplate(element)
            : context.StyleSharing?.TryCopy(element);

    /// <summary>
    /// Keeps the element's map as created, before the transitions and animations running are
    /// added and the layout changes it (e.g. the collapsed borders of a table), for a later layout
    /// (see <see cref="StyleReuse"/>), and gets the map to complete. A map this layout created
    /// (<paramref name="owned"/>) is kept as it is, and copied for the later layout only if it is
    /// changed (see <see cref="StyleMap.PreserveKept"/>): most elements' maps never are, and a
    /// copy of each was a large part of what a relayout allocated. A map taken from an earlier
    /// layout or shared with other elements is completed on a copy.
    /// </summary>
    private static Dictionary<string, string> KeepCreatedStyleMap(LayoutContext context, IElement element, Dictionary<string, string> map, bool owned)
    {
        if (context.CreatedStyleMaps is not { } kept || map is not StyleMap created || element is IPseudoElement)
        {
            return map;
        }

        if (owned)
        {
            created.KeepIn(kept, element);
            return created;
        }

        lock (kept)
        {
            kept[element] = created;
        }

        return created.Copy();
    }

    /// <summary>
    /// Keeps the map as it is for the later layout, if it is the one kept for it (see
    /// <see cref="KeepCreatedStyleMap"/>), before the map is changed in place.
    /// </summary>
    private static void BeforeStyleMapChange(Dictionary<string, string> map) => (map as StyleMap)?.PreserveKept();
}
