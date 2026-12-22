namespace TervForge.HtmlRenderer.HtmlParser.Svg.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using System;

    /// <summary>
    /// Represents the circle element of the SVG DOM.
    /// </summary>
    sealed class SvgCircleElement : SvgElement, ISvgCircleElement
    {
        public SvgCircleElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Circle, prefix)
        {
        }
    }
}
