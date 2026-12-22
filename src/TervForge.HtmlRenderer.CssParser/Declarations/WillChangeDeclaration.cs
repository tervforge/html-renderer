namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class WillChangeDeclaration
    {
        public static String Name = PropertyNames.WillChange;

        public static IValueConverter Converter = WillChangeConverter;

        public static ICssValue InitialValue = InitialValues.WillChangeDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
