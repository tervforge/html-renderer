namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ViewTransitionClassDeclaration
    {
        public static String Name = PropertyNames.ViewTransitionClass;

        public static IValueConverter Converter = ViewTransitionClassConverter;

        public static ICssValue InitialValue = InitialValues.ViewTransitionClassDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
