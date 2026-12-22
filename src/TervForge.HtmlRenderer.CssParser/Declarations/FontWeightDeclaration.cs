namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class FontWeightDeclaration
    {
        public static String Name = PropertyNames.FontWeight;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Font,
        };

        public static IValueConverter Converter = Or(FontWeightConverter, WeightIntegerConverter.Many(1, 2), WeightNumberConverter);

        public static ICssValue InitialValue = InitialValues.FontWeightDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited | PropertyFlags.Animatable;
    }
}
