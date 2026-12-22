namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackfaceVisibilityDeclaration
    {
        public static String Name = PropertyNames.BackfaceVisibility;

        public static IValueConverter Converter = BackfaceVisibilityConverter;

        public static ICssValue InitialValue = InitialValues.BackfaceVisibilityDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
