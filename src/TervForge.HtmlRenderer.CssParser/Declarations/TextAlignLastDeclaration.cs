namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TextAlignLastDeclaration
    {
        public static String Name = PropertyNames.TextAlignLast;

        public static IValueConverter Converter = TextAlignLastConverter;

        public static ICssValue InitialValue = InitialValues.TextAlignLastDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
