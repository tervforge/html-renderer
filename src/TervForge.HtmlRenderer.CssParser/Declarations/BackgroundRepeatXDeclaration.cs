namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundRepeatXDeclaration
    {
        public static String Name = PropertyNames.BackgroundRepeatX;

        public static String[] Shorthands = new[]
        {
            PropertyNames.BackgroundRepeat,
        };

        public static IValueConverter Converter = BackgroundRepeatConverter.FromList();

        public static ICssValue InitialValue = InitialValues.BackgroundRepeatHorizontalDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
