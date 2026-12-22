#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class StrokeDeclaration
    {
        public static String Name = PropertyNames.Stroke;

        public static IValueConverter Converter = PaintConverter;

        public static ICssValue InitialValue = null;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
