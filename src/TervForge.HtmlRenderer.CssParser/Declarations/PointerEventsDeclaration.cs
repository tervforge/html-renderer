namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class PointerEventsDeclaration
    {
        public static String Name = PropertyNames.PointerEvents;

        public static IValueConverter Converter = PointerEventConverter;

        public static ICssValue InitialValue = InitialValues.PointerEventsDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
