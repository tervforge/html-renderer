namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// The code HTML element.
    /// </summary>
    sealed class HtmlCodeElement : HtmlElement
    {
        public HtmlCodeElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Code, prefix, NodeFlags.HtmlFormatting)
        {
        }
    }
}
