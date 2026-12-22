namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML br element.
    /// </summary>
    sealed class HtmlBreakRowElement : HtmlElement, IHtmlBreakRowElement
    {
        public HtmlBreakRowElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Br, prefix, NodeFlags.Special | NodeFlags.SelfClosing)
        {
        }
    }
}
