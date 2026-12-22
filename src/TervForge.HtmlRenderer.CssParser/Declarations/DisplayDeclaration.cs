namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class DisplayDeclaration
    {
        public static String Name = PropertyNames.Display;

        public static IValueConverter Converter = DisplayModeConverter;

        public static ICssValue InitialValue = InitialValues.DisplayDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
