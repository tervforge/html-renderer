namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML bgsound element.
    /// </summary>
    [DomHistorical]
    sealed class HtmlBgsoundElement : HtmlElement
    {
        public HtmlBgsoundElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Bgsound, prefix, NodeFlags.Special | NodeFlags.SelfClosing)
        {
        }
    }
}
