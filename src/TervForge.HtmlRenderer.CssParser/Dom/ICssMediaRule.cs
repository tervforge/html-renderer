namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;

    /// <summary>
    /// Represents a @media CSS rule.
    /// </summary>
    [DomName("CSSMediaRule")]
    public interface ICssMediaRule : ICssConditionRule
    {
        /// <summary>
        /// Gets a list of media types for this rule.
        /// </summary>
        [DomName("media")]
        [DomPutForwards("mediaText")]
        IMediaList Media { get; }
    }
}
