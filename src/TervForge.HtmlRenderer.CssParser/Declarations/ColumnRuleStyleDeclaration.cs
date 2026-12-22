namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ColumnRuleStyleDeclaration
    {
        public static String Name = PropertyNames.ColumnRuleStyle;

        public static String[] Shorthands = new[]
        {
            PropertyNames.ColumnRule,
        };

        public static IValueConverter Converter = LineStyleConverter;

        public static ICssValue InitialValue = InitialValues.ColumnRuleStyleDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
