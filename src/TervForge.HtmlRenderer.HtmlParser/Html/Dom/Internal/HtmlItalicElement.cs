namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// The i HTML element.
    /// </summary>
    sealed class HtmlItalicElement : HtmlElement
    {
        public HtmlItalicElement(Document owner, String? prefix = null)
            : base(owner, TagNames.I, prefix, NodeFlags.HtmlFormatting)
        {
        }
    }
}
