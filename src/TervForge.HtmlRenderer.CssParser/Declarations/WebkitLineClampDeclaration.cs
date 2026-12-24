namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    /// <summary>
    /// `-webkit-line-clamp: none | &lt;integer&gt;`, which every browser supports (CSS Overflow 4
    /// §5.2 keeps it for compatibility), so it cascades like any other property.
    /// </summary>
    static class WebkitLineClampDeclaration
    {
        public static String Name = PropertyNames.WebkitLineClamp;

        public static IValueConverter Converter = Or(NaturalIntegerConverter, None);

        public static ICssValue InitialValue = InitialValues.WebkitLineClampDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
