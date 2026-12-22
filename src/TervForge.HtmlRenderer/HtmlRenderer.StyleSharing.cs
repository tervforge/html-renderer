namespace TervForge.HtmlRenderer;

using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.CssParser.Parser;
using TervForge.HtmlRenderer.HtmlParser.Dom;

public sealed partial class HtmlRenderer
{
    private const string DisableStyleSharingSwitch = "TervForge.HtmlRenderer.DisableStyleSharing";

    /// <summary>
    /// Lets elements styled alike share the work of creating their style maps. An element with the
    /// same name and attributes as another, under a parent of the same kind (and so on up to the
    /// root), matches the same rules and inherits the same values, so its map is a copy of the
    /// other's: a page of results repeats one table cell thousands of times. Rules that tell such
    /// elements apart otherwise turn it off (sibling combinators, <c>:has()</c>, the pseudo-classes
    /// of state), except the structural pseudo-classes, whose matches become part of the kind.
    /// </summary>
    /// <remarks>
    /// Only for a full layout: an incremental one changes elements after their kinds were taken
    /// (see <see cref="Stop"/>). The copies are the maps as created, before their completion with
    /// what is running on the element (see <see cref="CompleteStyleMap"/>), which each element
    /// gets on its own; layout changes the maps of some elements (e.g. collapsed borders of
    /// cells), which is why they are copies.
    /// </remarks>
    private sealed class StyleSharing
    {
        // elements whose state is not in their attributes (e.g. a value typed in) or is styled by a pseudo-class
        private static readonly HashSet<string> s_unshared = new(StringComparer.OrdinalIgnoreCase)
        {
            "input", "select", "textarea", "button", "option", "optgroup", "datalist", "progress", "meter", "output", "slot",
        };

        // pseudo-classes that tell elements of the same kind apart in no other way than this one does
        private static readonly HashSet<string> s_alike = new(StringComparer.OrdinalIgnoreCase)
        {
            // an element's attributes and its ancestors' are part of its kind
            "root", "link", "any-link", "visited", "not", "is", "where", "matches",
            // focus and popovers: elements with them are not shared (see IsShareable)
            "focus", "popover-open",
        };

        private static readonly HashSet<string> s_structural = new(StringComparer.OrdinalIgnoreCase)
        {
            "first-child", "last-child", "only-child", "nth-child", "nth-last-child",
            "first-of-type", "last-of-type", "only-of-type", "nth-of-type", "nth-last-of-type",
        };

        // what the selector of a rule allows, by rule: the rules are looked at for every layout
        private static readonly ConditionalWeakTable<ISelector, SelectorSharing> s_selectors = new();

        /// <param name="Shares">If elements may share their maps under the selector.</param>
        /// <param name="Structural">The compounds with a structural pseudo-class.</param>
        private sealed record SelectorSharing(bool Shares, string[] Structural);

        private readonly object _lock = new();
        private readonly ISelector[] _structural;
        private readonly Dictionary<(int Parent, string Key), int> _kinds = new();
        private readonly Dictionary<IElement, int> _elementKinds = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<int, StyleMap> _templates = new();
        private readonly StringBuilder _key = new();
        private bool _stopped;

        private StyleSharing(ISelector[] structural) => _structural = structural;

        public static StyleSharing? Create(IDocument document)
        {
            if (AppContext.TryGetSwitch(DisableStyleSharingSwitch, out var isDisabled) && isDisabled)
            {
                return null;
            }

            var structural = new HashSet<string>(StringComparer.Ordinal);

            foreach (var sheet in document.StyleSheets.OfType<ICssStyleSheet>())
            {
                if (!Allows(sheet.Rules, structural))
                {
                    return null;
                }
            }

            var parser = document.Context.GetService<ICssSelectorParser>();
            var selectors = new List<ISelector>();

            foreach (var compound in structural)
            {
                if (parser?.ParseSelector(compound) is not { } selector)
                {
                    return null;
                }

                selectors.Add(selector);
            }

            return new StyleSharing([.. selectors]);
        }

        /// <summary>Stops sharing: the elements may change from now on.</summary>
        public void Stop()
        {
            lock (_lock)
            {
                _stopped = true;
            }
        }

        /// <summary>Gets the kind of the element, or -1 if it is not shared.</summary>
        public int KindOf(IElement element)
        {
            lock (_lock)
            {
                return _stopped ? -1 : GetKind(element);
            }
        }

        /// <summary>Gets a copy of the map of the element's kind, if one was kept.</summary>
        public StyleMap? TryCopy(IElement element)
        {
            lock (_lock)
            {
                return !_stopped && GetKind(element) is var kind and >= 0 && _templates.TryGetValue(kind, out var template) ? template.Copy() : null;
            }
        }

        /// <summary>
        /// Gets the map of the element's kind itself, if one was kept, for an element whose map is
        /// kept as created and completed on a copy (see <see cref="KeepCreatedStyleMap"/>), which
        /// changes neither.
        /// </summary>
        public StyleMap? TryGetTemplate(IElement element)
        {
            lock (_lock)
            {
                return !_stopped && GetKind(element) is var kind and >= 0 && _templates.TryGetValue(kind, out var template) ? template : null;
            }
        }

        /// <summary>Keeps a copy of the element's map, as created, for the other elements of its kind.</summary>
        public void Keep(IElement element, Dictionary<string, string> map)
        {
            lock (_lock)
            {
                if (!_stopped && map is StyleMap styleMap && GetKind(element) is var kind and >= 0 && !_templates.ContainsKey(kind))
                {
                    _templates[kind] = styleMap.Copy();
                }
            }
        }

        public bool HasTemplate(int kind)
        {
            lock (_lock)
            {
                return _templates.ContainsKey(kind);
            }
        }

        // from the nearest ancestor of a known kind down, so a deep document needs no deep recursion
        private int GetKind(IElement element)
        {
            if (_elementKinds.TryGetValue(element, out var known))
            {
                return known;
            }

            var chain = new Stack<IElement>();
            var parentKind = 0;

            for (var current = element; ; current = current.ParentElement!)
            {
                chain.Push(current);

                if (current.ParentElement is not { } parent)
                {
                    // in a shadow tree or a detached subtree, other rules apply
                    parentKind = current.Parent is IDocument ? 0 : -1;
                    break;
                }

                if (_elementKinds.TryGetValue(parent, out parentKind))
                {
                    break;
                }
            }

            while (chain.Count > 0)
            {
                var current = chain.Pop();
                var kind = -1;

                if (parentKind >= 0 && IsShareable(current))
                {
                    var key = (parentKind, KeyOf(current));

                    if (!_kinds.TryGetValue(key, out kind))
                    {
                        _kinds[key] = kind = _kinds.Count + 1;
                    }
                }

                _elementKinds[current] = parentKind = kind;
            }

            return parentKind;
        }

        private static bool IsShareable(IElement element) =>
            element is not IPseudoElement && element.ShadowRoot is null && !element.IsFocused &&
            !s_unshared.Contains(element.LocalName) && !element.HasAttribute("popover");

        private string KeyOf(IElement element)
        {
            var key = _key.Clear().Append(element.NamespaceUri).Append('\0').Append(element.LocalName);

            foreach (var attribute in element.Attributes)
            {
                key.Append('\0').Append(attribute.NamespaceUri).Append('\0').Append(attribute.Name).Append('\0').Append(attribute.Value);
            }

            key.Append('\0');

            foreach (var selector in _structural)
            {
                key.Append(selector.Match(element, null) ? '1' : '0');
            }

            return key.ToString();
        }

        private static bool Allows(ICssRuleList rules, HashSet<string> structural)
        {
            foreach (var rule in rules)
            {
                var allows = rule switch
                {
                    ICssStyleRule style => Allows(style, structural) && Allows(style.Rules, structural),
                    // the size of a container differs from element to element
                    ICssGroupingRule group when group.GetType().Name.Contains("Container", StringComparison.Ordinal) => false,
                    ICssGroupingRule group => Allows(group.Rules, structural),
                    ICssImportRule { Sheet: { } sheet } => Allows(sheet.Rules, structural),
                    _ => true,
                };

                if (!allows)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Allows(ICssStyleRule rule, HashSet<string> structural)
        {
            if (rule.Selector is not { } selector)
            {
                return true;
            }

            var sharing = s_selectors.GetValue(selector, static selector => Scan(selector.Text));
            structural.UnionWith(sharing.Structural);
            return sharing.Shares;
        }

        private static SelectorSharing Scan(string selector)
        {
            var structural = new List<string>();
            var compoundStart = 0;
            var isStructural = false;

            for (var i = 0; i < selector.Length; i++)
            {
                switch (selector[i])
                {
                    case '"' or '\'':
                        i = SkipString(selector, i);
                        break;
                    case '[':
                        i = SkipTo(selector, i, '[', ']');
                        break;
                    case '\\':
                        i++;
                        break;
                    case '+' or '~':
                        return new SelectorSharing(false, []);
                    case ',' or '>' or ' ' or '\t' or '\n' or '\r' or '\f':
                        EndCompound(i);
                        compoundStart = i + 1;
                        break;
                    case ':' when i + 1 < selector.Length && selector[i + 1] == ':':
                        // a pseudo-element is styled with its originating element
                        i++;
                        break;
                    case ':':
                        var nameEnd = i + 1;

                        while (nameEnd < selector.Length && (char.IsLetterOrDigit(selector[nameEnd]) || selector[nameEnd] == '-'))
                        {
                            nameEnd++;
                        }

                        var name = selector[(i + 1)..nameEnd];

                        if (s_structural.Contains(name))
                        {
                            // `of S` filters the siblings counted by another selector
                            var end = nameEnd < selector.Length && selector[nameEnd] == '(' ? SkipTo(selector, nameEnd, '(', ')') : nameEnd - 1;

                            if (selector.AsSpan(nameEnd, end - nameEnd + 1).Contains(" of ", StringComparison.OrdinalIgnoreCase))
                            {
                                return new SelectorSharing(false, []);
                            }

                            isStructural = true;
                            i = end;
                        }
                        else if (s_alike.Contains(name))
                        {
                            // the arguments of :not() and the like are scanned on
                            i = nameEnd < selector.Length && selector[nameEnd] == '(' ? nameEnd : nameEnd - 1;
                        }
                        else
                        {
                            return new SelectorSharing(false, []);
                        }

                        break;
                }
            }

            EndCompound(selector.Length);
            return new SelectorSharing(true, [.. structural]);

            void EndCompound(int end)
            {
                if (isStructural && selector[compoundStart..end].Trim() is { Length: > 0 } compound)
                {
                    structural.Add(compound);
                }

                isStructural = false;
            }
        }

        private static int SkipString(string text, int start)
        {
            for (var i = start + 1; i < text.Length; i++)
            {
                if (text[i] == '\\')
                {
                    i++;
                }
                else if (text[i] == text[start])
                {
                    return i;
                }
            }

            return text.Length - 1;
        }

        private static int SkipTo(string text, int start, char open, char close)
        {
            var depth = 0;

            for (var i = start; i < text.Length; i++)
            {
                if (text[i] is '"' or '\'')
                {
                    i = SkipString(text, i);
                }
                else if (text[i] == open)
                {
                    depth++;
                }
                else if (text[i] == close && --depth == 0)
                {
                    return i;
                }
            }

            return text.Length - 1;
        }
    }
}
