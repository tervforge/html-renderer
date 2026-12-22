namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// The bold HTML element.
    /// </summary>
    sealed class HtmlBoldElement : HtmlElement
    {
        public HtmlBoldElement(Document owner, String? prefix = null)
            : base(owner, TagNames.B, prefix, NodeFlags.HtmlFormatting)
        {
        }
    }
}
