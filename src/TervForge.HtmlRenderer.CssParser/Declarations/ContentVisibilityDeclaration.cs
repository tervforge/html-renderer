namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ContentVisibilityDeclaration
    {
        public static String Name = PropertyNames.ContentVisibility;

        public static IValueConverter Converter = ContentVisibilityConverter;

        public static ICssValue InitialValue = InitialValues.ContentVisibilityDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
