namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ForcedColorAdjustDeclaration
    {
        public static String Name = PropertyNames.ForcedColorAdjust;

        public static IValueConverter Converter = ForcedColorAdjustConverter;

        public static ICssValue InitialValue = InitialValues.ForcedColorAdjustDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
