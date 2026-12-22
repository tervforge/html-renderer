namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundSizeDeclaration
    {
        public static String Name = PropertyNames.BackgroundSize;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Background,
        };

        public static IValueConverter Converter = BackgroundSizeConverter.FromList();

        public static ICssValue InitialValue = InitialValues.BackgroundSizeDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
