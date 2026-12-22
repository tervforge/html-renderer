#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TextDecorationDeclaration
    {
        public static String Name = PropertyNames.TextDecoration;

        public static IValueConverter Converter = AggregateTuple(
            WithAny(
                ColorConverter.Option(InitialValues.TextDecorationColorDecl),
                TextDecorationStyleConverter.Option(InitialValues.TextDecorationStyleDecl),
                TextDecorationLinesConverter.Option(InitialValues.TextDecorationLineDecl)));

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.Animatable | PropertyFlags.Shorthand;

        public static String[] Longhands = new[]
        {
            PropertyNames.TextDecorationColor,
            PropertyNames.TextDecorationStyle,
            PropertyNames.TextDecorationLine,
        };
    }
}
