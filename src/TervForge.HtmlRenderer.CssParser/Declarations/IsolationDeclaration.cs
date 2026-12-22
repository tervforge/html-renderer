namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class IsolationDeclaration
    {
        public static String Name = PropertyNames.Isolation;

        public static IValueConverter Converter = IsolationConverter;

        public static ICssValue InitialValue = InitialValues.IsolationDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
