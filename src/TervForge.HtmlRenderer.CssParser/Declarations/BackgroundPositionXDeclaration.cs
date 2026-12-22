namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundPositionXDeclaration
    {
        public static String Name = PropertyNames.BackgroundPositionX;

        public static String[] Shorthands = new[]
        {
            PropertyNames.BackgroundPosition,
        };

        public static IValueConverter Converter = PointXConverter.FromList().BoxRelative();

        public static ICssValue InitialValue = InitialValues.BackgroundPositionXDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
