namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TranslateDeclaration
    {
        public static String Name = PropertyNames.Translate;

        public static IValueConverter Converter = TranslateConverter;

        public static ICssValue InitialValue = InitialValues.TranslateDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
