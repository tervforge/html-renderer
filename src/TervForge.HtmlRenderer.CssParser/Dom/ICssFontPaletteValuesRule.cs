namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Attributes;
    using System;

    /// <summary>
    /// Represents a @font-palette-values CSS rule.
    /// </summary>
    [DomName("CSSFontPaletteValuesRule")]
    public interface ICssFontPaletteValuesRule : ICssRule, ICssProperties
    {
        /// <summary>
        /// Gets the rule name.
        /// </summary>
        [DomName("name")]
        String Name { get; }
    }
}
