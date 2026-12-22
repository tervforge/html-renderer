namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class GridAutoRowsDeclaration
    {
        public static readonly String Name = PropertyNames.GridAutoRows;

        public static readonly IValueConverter Converter = GridAutoConverter;

        public static readonly ICssValue InitialValue = InitialValues.GridAutoRowsDecl;

        public static readonly PropertyFlags Flags = PropertyFlags.None;
    }
}
