namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// The class for an unknown HTML element.
    /// </summary>
    sealed class HtmlUnknownElement : HtmlElement, IHtmlUnknownElement
    {
        public HtmlUnknownElement(Document owner, String localName, String? prefix = null, NodeFlags flags = NodeFlags.None)
            : base(owner, localName, prefix, flags)
        {
        }
    }
}
