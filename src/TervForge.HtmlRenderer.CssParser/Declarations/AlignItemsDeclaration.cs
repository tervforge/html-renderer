namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class AlignItemsDeclaration
    {
        public static String Name = PropertyNames.AlignItems;

        public static IValueConverter Converter = AlignItemsConverter;

        public static ICssValue InitialValue = InitialValues.AlignItemsDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
