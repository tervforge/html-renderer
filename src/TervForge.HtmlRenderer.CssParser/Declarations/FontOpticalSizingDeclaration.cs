namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontOpticalSizingDeclaration
    {
        public static String Name = PropertyNames.FontOpticalSizing;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Font,
        };

        public static IValueConverter Converter = FontOpticalSizingConverter;

        public static ICssValue InitialValue = InitialValues.FontOpticalSizingDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
