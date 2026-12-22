namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class GridTemplateColumnsDeclaration
    {
        public static readonly String Name = PropertyNames.GridTemplateColumns;

        public static readonly String[] Shorthands = new[]
        {
            PropertyNames.Grid,
            PropertyNames.GridTemplate,
        };

        public static readonly IValueConverter Converter = GridTemplateConverter;

        public static readonly ICssValue InitialValue = InitialValues.GridTemplateColumnsDecl;

        public static readonly PropertyFlags Flags = PropertyFlags.None;
    }
}
