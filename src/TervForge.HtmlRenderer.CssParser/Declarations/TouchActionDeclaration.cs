namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TouchActionDeclaration
    {
        public static String Name = PropertyNames.TouchAction;

        public static IValueConverter Converter = TouchActionConverter;

        public static ICssValue InitialValue = InitialValues.TouchActionDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
