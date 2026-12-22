namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontVariantEastAsianDeclaration
    {
        public static String Name = PropertyNames.FontVariantEastAsian;

        public static IValueConverter Converter = FontVariantEastAsianConverter;

        public static ICssValue InitialValue = InitialValues.FontVariantEastAsianDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
