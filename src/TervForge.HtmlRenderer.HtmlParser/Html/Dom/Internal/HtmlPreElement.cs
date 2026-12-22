namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML pre element.
    /// </summary>
    sealed class HtmlPreElement : HtmlElement, IHtmlPreElement
    {
        public HtmlPreElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Pre, prefix, NodeFlags.Special | NodeFlags.LineTolerance)
        {
        }
    }
}
