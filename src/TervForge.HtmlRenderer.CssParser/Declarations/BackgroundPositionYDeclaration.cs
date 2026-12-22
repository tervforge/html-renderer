namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundPositionYDeclaration
    {
        public static String Name = PropertyNames.BackgroundPositionY;

        public static String[] Shorthands = new[]
        {
            PropertyNames.BackgroundPosition,
        };

        public static IValueConverter Converter = PointYConverter.FromList().BoxRelative();

        public static ICssValue InitialValue = InitialValues.BackgroundPositionYDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
