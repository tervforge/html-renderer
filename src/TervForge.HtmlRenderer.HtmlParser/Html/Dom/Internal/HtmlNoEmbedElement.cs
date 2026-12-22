namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents a noembed HTML element.
    /// </summary>
    sealed class HtmlNoEmbedElement : HtmlElement
    {
        public HtmlNoEmbedElement(Document owner, String? prefix = null)
            : base(owner, TagNames.NoEmbed, prefix, NodeFlags.Special | NodeFlags.LiteralText)
        {
        }
    }
}
