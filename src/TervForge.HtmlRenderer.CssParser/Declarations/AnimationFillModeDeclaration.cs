namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AnimationFillModeDeclaration
    {
        public static String Name = PropertyNames.AnimationFillMode;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Animation,
        };

        public static IValueConverter Converter = AnimationFillStyleConverter.FromList();

        public static ICssValue InitialValue = InitialValues.AnimationFillModeDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
