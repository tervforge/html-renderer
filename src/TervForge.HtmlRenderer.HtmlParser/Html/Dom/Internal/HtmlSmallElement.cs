namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// The small HTML element.
    /// </summary>
    sealed class HtmlSmallElement : HtmlElement
    {
        public HtmlSmallElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Small, prefix, NodeFlags.HtmlFormatting)
        {
        }
    }
}
