namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ColumnRuleWidthDeclaration
    {
        public static String Name = PropertyNames.ColumnRuleWidth;

        public static String[] Shorthands = new[]
        {
            PropertyNames.ColumnRule,
        };

        public static IValueConverter Converter = LineWidthConverter;

        public static ICssValue InitialValue = InitialValues.ColumnRuleWidthDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
