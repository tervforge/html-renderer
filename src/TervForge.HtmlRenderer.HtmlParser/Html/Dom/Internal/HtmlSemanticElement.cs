namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents an HTML element with only semantic meaning.
    /// </summary>
    sealed class HtmlSemanticElement : HtmlElement
    {
        public HtmlSemanticElement(Document owner, String name, String? prefix = null)
            : base(owner, name, prefix, NodeFlags.Special)
        {
        }
    }
}
