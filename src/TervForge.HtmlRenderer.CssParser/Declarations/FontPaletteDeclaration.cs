namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontPaletteDeclaration
    {
        public static String Name = PropertyNames.FontPalette;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Font,
        };

        public static IValueConverter Converter = FontPaletteConverter;

        public static ICssValue InitialValue = InitialValues.FontPaletteDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
