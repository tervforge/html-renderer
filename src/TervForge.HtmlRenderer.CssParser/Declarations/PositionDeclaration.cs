namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PositionDeclaration
    {
        public static String Name = PropertyNames.Position;

        public static IValueConverter Converter = PositionModeConverter;

        public static ICssValue InitialValue = InitialValues.PositionDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
