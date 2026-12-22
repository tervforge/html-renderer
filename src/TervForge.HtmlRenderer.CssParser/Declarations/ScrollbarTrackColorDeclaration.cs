namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ScrollbarTrackColorDeclaration
    {
        public static String Name = PropertyNames.ScrollbarTrackColor;

        public static IValueConverter Converter = ColorConverter;

        public static ICssValue InitialValue = InitialValues.ScrollbarTrackColorDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
