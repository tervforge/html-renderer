namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TextShadowDeclaration
    {
        public static String Name = PropertyNames.TextShadow;

        public static IValueConverter Converter = MultipleShadowConverter;

        public static ICssValue InitialValue = InitialValues.TextShadowDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited | PropertyFlags.Animatable;
    }
}
