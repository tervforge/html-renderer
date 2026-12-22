namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class MixBlendModeDeclaration
    {
        public static String Name = PropertyNames.MixBlendMode;

        public static IValueConverter Converter = MixBlendModeConverter;

        public static ICssValue InitialValue = InitialValues.MixBlendModeDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
