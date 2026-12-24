namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    /// <summary>
    /// `-webkit-text-fill-color: &lt;color&gt;`, the color glyphs are filled with in every browser
    /// (CSS Compatibility); `currentcolor`, its initial value, is the element's own `color`.
    /// </summary>
    static class WebkitTextFillColorDeclaration
    {
        public static String Name = PropertyNames.WebkitTextFillColor;

        public static IValueConverter Converter = ColorConverter;

        public static ICssValue InitialValue = InitialValues.WebkitTextFillColorDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited | PropertyFlags.Animatable;
    }
}
