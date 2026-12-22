namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the HTML dir element.
    /// This element is obsolete since HTML 4.01.
    /// </summary>
    [DomHistorical]
    sealed class HtmlDirectoryElement : HtmlElement
    {
        public HtmlDirectoryElement(Document owner, String? prefix = null)
            : base (owner, TagNames.Dir, prefix, NodeFlags.Special)
        {
        }
    }
}
