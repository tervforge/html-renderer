namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;

    /// <summary>
    /// Represents a @view-transition CSS rule.
    /// </summary>
    [DomName("CSSViewTransitionRule")]
    public interface ICssViewTransitionRule : ICssRule, ICssProperties
    {
    }
}
