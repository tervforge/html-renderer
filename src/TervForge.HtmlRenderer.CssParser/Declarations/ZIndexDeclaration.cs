namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ZIndexDeclaration
    {
        public static String Name = PropertyNames.ZIndex;

        public static IValueConverter Converter = OptionalIntegerConverter;

        public static ICssValue InitialValue = InitialValues.ZIndexDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
