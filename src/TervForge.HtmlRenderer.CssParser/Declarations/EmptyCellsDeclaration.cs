namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class EmptyCellsDeclaration
    {
        public static String Name = PropertyNames.EmptyCells;

        public static IValueConverter Converter = EmptyCellsConverter;

        public static ICssValue InitialValue = InitialValues.EmptyCellsDecl;

        public static PropertyFlags Flags = PropertyFlags.Inherited;
    }
}
