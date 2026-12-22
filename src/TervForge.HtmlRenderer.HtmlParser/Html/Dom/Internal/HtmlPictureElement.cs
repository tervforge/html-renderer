namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML picture element.
    /// </summary>
    sealed class HtmlPictureElement : HtmlElement, IHtmlPictureElement
    {
        public HtmlPictureElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Picture, prefix)
        {
        }
    }
}
