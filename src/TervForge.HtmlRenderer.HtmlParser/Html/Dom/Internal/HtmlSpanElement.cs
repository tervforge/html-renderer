namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML span element.
    /// </summary>
    sealed class HtmlSpanElement : HtmlElement, IHtmlSpanElement
    {
        public HtmlSpanElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Span, prefix)
        {
        }
    }
}
