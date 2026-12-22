namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PositionTryOrderDeclaration
    {
        public static String Name = PropertyNames.PositionTryOrder;

        public static IValueConverter Converter = PositionTryOrderConverter;

        public static ICssValue InitialValue = InitialValues.PositionTryOrderDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
