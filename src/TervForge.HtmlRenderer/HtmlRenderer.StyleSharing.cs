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
        /// <param name="Ids">The ids the selector matches by.</param>
        /// <param name="Attributes">The names of the attributes the selector matches by.</param>
        private sealed record SelectorSharing(bool Shares, string[] Structural, string[] Ids, string[] Attributes);

        // what the rules of the document match elements by
        private sealed class Referenced
        {
            public HashSet<string> Structural { get; } = new(StringComparer.Ordinal);
            // ids of quirks mode match whatever their case
            public HashSet<string> Ids { get; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        private readonly object _lock = new();
        private readonly ISelector[] _structural;
        private readonly HashSet<string> _ids;
        private readonly HashSet<string> _attributes;
        private readonly bool _escapedIds;
        private readonly Dictionary<(int Parent, string Key), int> _kinds = new();
        private readonly Dictionary<IElement, int> _elementKinds = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<int, StyleMap> _templates = new();
        private readonly Dictionary<int, MotionFacts> _motionFacts = new();
        private readonly StringBuilder _key = new();
        private bool _stopped;

        private StyleSharing(ISelector[] structural, HashSet<string> ids, HashSet<string> attributes)
        {
            _structural = structural;
            _ids = ids;
            _attributes = attributes;
            _escapedIds = ids.Any(static id => id.Contains('\\'));
        }

        /// <summary>
        /// Gets a new sharing with what this one found the rules of the document to allow, for
        /// another relayout of a part of it under the same rules: a page changed on every key
        /// typed is laid out again as often, and reading its style sheets each time is no cheaper.
        /// </summary>
        public StyleSharing Renew() => new(_structural, _ids, _attributes);

        public static StyleSharing? Create(IDocument document)
        {
            if (AppContext.TryGetSwitch(DisableStyleSharingSwitch, out var isDisabled) && isDisabled)
            {
                return null;
            }

            var referenced = new Referenced();

            foreach (var sheet in document.GetEffectiveStyleSheets())
            {
                if (!Allows(sheet.Rules, referenced))
                {
                    return null;
                }
            }

            var parser = document.Context.GetService<ICssSelectorParser>();
            var selectors = new List<ISelector>();

            foreach (var compound in referenced.Structural)
            {
                if (parser?.ParseSelector(compound) is not { } selector)
                {
                    return null;
                }

                selectors.Add(selector);
            }

            return new StyleSharing([.. selectors], referenced.Ids, referenced.Attributes);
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
        public void Keep(IElement element, StyleMap map)
        {
            lock (_lock)
            {
                if (!_stopped && map is StyleMap styleMap && GetKind(element) is var kind and >= 0 && !_templates.ContainsKey(kind))
                {
                    _templates[kind] = styleMap.Copy();
                }
            }
        }

        /// <summary>
        /// Gets what the computed style of the element's kind declares of animations and
        /// transitions, read from the style of the first element of the kind asked about: the
        /// elements of a kind compute the same values.
        /// </summary>
        public MotionFacts? GetMotionFacts(IElement element, ICssStyleDeclaration style)
        {
            lock (_lock)
            {
                if (_stopped || GetKind(element) is not (>= 0 and var kind))
                {
                    return null;
                }

                if (!_motionFacts.TryGetValue(kind, out var facts))
                {
                    _motionFacts[kind] = facts = MotionFacts.Read(style);
                }

                return facts;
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
                if (IsUnstyled(attribute))
                {
                    continue;
                }

                key.Append('\0').Append(attribute.NamespaceUri).Append('\0').Append(attribute.Name).Append('\0').Append(attribute.Value);
            }

            key.Append('\0');

            foreach (var selector in _structural)
            {
                key.Append(selector.Match(element, null) ? '1' : '0');
            }

            return key.ToString();
        }

        // An attribute no rule matches by and no style reads leaves elements alike: the ids that
        // tell the options of a list apart, the data and the accessibility of scripts. (The default
        // styles and the presentational hints match by none of them.)
        private bool IsUnstyled(IAttr attribute) =>
            attribute.NamespaceUri is null && (attribute.Name == "id"
                ? !_escapedIds && !_ids.Contains(attribute.Value)
                : (attribute.Name.StartsWith("data-", StringComparison.Ordinal) || attribute.Name.StartsWith("aria-", StringComparison.Ordinal) ||
                   attribute.Name is "role" or "tabindex") && !_attributes.Contains(attribute.Name));

        private static bool Allows(ICssRuleList rules, Referenced referenced)
        {
            foreach (var rule in rules)
            {
                var allows = rule switch
                {
                    ICssStyleRule style => Allows(style, referenced) && Allows(style.Rules, referenced),
                    // the size of a container differs from element to element
                    ICssGroupingRule group when group.GetType().Name.Contains("Container", StringComparison.Ordinal) => false,
                    ICssGroupingRule group => Allows(group.Rules, referenced),
                    ICssImportRule { Sheet: { } sheet } => Allows(sheet.Rules, referenced),
                    _ => true,
                };

                if (!allows)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Allows(ICssStyleRule rule, Referenced referenced)
        {
            if (rule.Selector is not { } selector)
            {
                return true;
            }

            var sharing = s_selectors.GetValue(selector, static selector => Scan(selector.Text));
            referenced.Structural.UnionWith(sharing.Structural);
            referenced.Ids.UnionWith(sharing.Ids);
            referenced.Attributes.UnionWith(sharing.Attributes);
            return sharing.Shares;
        }

        private static SelectorSharing Scan(string selector)
        {
            var structural = new List<string>();
            var ids = new List<string>();
            var attributes = new List<string>();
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
                        var close = SkipTo(selector, i, '[', ']');
                        attributes.Add(AttributeName(selector[(i + 1)..close]));
                        i = close;
                        break;
                    case '#':
                        var idEnd = i + 1;

                        while (idEnd < selector.Length && (char.IsLetterOrDigit(selector[idEnd]) || selector[idEnd] is '-' or '_' or '\\' || selector[idEnd] > 127))
                        {
                            idEnd += selector[idEnd] == '\\' ? 2 : 1;
                        }

                        // an escaped id is kept as written, which tells every id apart (see IsUnstyled)
                        ids.Add(selector[(i + 1)..Math.Min(idEnd, selector.Length)]);
                        i = idEnd - 1;
                        break;
                    case '\\':
                        i++;
                        break;
                    case '+' or '~':
                        return new SelectorSharing(false, [], [], []);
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
                                return new SelectorSharing(false, [], [], []);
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
                            return new SelectorSharing(false, [], [], []);
                        }

                        break;
                }
            }

            EndCompound(selector.Length);
            return new SelectorSharing(true, [.. structural], [.. ids], [.. attributes]);

            void EndCompound(int end)
            {
                if (isStructural && selector[compoundStart..end].Trim() is { Length: > 0 } compound)
                {
                    structural.Add(compound);
                }

                isStructural = false;
            }
        }

        // the name of `[name]`, `[ns|name="v" i]`, `[name|="v"]`
        private static string AttributeName(string inner)
        {
            var nameStart = 0;

            for (var i = 0; i < inner.Length; i++)
            {
                switch (inner[i])
                {
                    case '|' when i + 1 < inner.Length && inner[i + 1] != '=':
                        nameStart = i + 1;
                        break;
                    case '=' or '~' or '^' or '$' or '*' or '|' when !(inner[i] == '*' && i + 1 < inner.Length && inner[i + 1] == '|'):
                        return inner[nameStart..i].Trim();
                }
            }

            return inner[nameStart..].Trim();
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
