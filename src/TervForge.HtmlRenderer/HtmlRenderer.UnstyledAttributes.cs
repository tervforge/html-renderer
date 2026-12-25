namespace TervForge.HtmlRenderer;

using System.Linq;
using System.Text.RegularExpressions;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.HtmlParser.Dom;

public sealed partial class HtmlRenderer
{
    /// <summary>
    /// Tells the attributes that change nothing painted: the data, the accessibility (aria-*,
    /// role) and the focus order (tabindex) of scripts, as long as no rule of the document matches
    /// by them and no `attr()` reads them. Search boxes and their suggestions change such
    /// attributes on every key typed (aria-expanded, aria-activedescendant, data-*), which needs
    /// no layout. The default styles and the presentational hints read none of them.
    /// </summary>
    private sealed partial class UnstyledAttributes
    {
        private readonly HashSet<string> _matched = new(StringComparer.OrdinalIgnoreCase);
        private bool _readsAttributes;

        /// <summary>Reads what the rules of the document match by.</summary>
        public static UnstyledAttributes Of(IDocument document)
        {
            var attributes = new UnstyledAttributes();

            foreach (var sheet in document.GetEffectiveStyleSheets())
            {
                attributes.Read(sheet.Rules);
            }

            return attributes;
        }

        public bool IsUnstyled(IMutationRecord record) =>
            !_readsAttributes &&
            record is { Type: "attributes", AttributeNamespace: null, AttributeName: { } name, Target: IElement element } &&
            (name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal) || name is "role" or "tabindex") &&
            !_matched.Contains(name) &&
            // a shadow tree has style sheets of its own
            element.GetRoot() is IDocument;

        private void Read(ICssRuleList rules)
        {
            foreach (var rule in rules)
            {
                switch (rule)
                {
                    case ICssStyleRule style:
                        if (style.SelectorText is { } selector)
                        {
                            foreach (Match match in AttributeSelector().Matches(selector))
                            {
                                _matched.Add(match.Groups[1].Value);
                            }
                        }

                        if (style.Style.CssText is var text && text.Contains("attr(", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (Match match in AttributeFunction().Matches(text))
                            {
                                if (match.Groups[1].Success)
                                {
                                    _matched.Add(match.Groups[1].Value);
                                }
                                else
                                {
                                    // e.g. attr(var(--name)): any attribute may be read
                                    _readsAttributes = true;
                                }
                            }
                        }

                        Read(style.Rules);
                        break;
                    case ICssGroupingRule group:
                        Read(group.Rules);
                        break;
                    case ICssImportRule { Sheet: { } sheet }:
                        Read(sheet.Rules);
                        break;
                }
            }
        }

        // `[name`, `[ns|name`, `[*|name`, `[|name` (an escaped name is taken as far as it is plain)
        [GeneratedRegex(@"\[\s*(?:[\w*-]*\|(?!=))?([\w-]+)")]
        private static partial Regex AttributeSelector();

        // `attr(name`, `attr(ns|name`, or the name in some other form (group 1 missing)
        [GeneratedRegex(@"attr\(\s*(?:(?:[\w*-]*\|)?([\w-]+)\b(?!\())?", RegexOptions.IgnoreCase)]
        private static partial Regex AttributeFunction();
    }
}
