namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class TableLayoutDeclaration
    {
        public static String Name = PropertyNames.TableLayout;

        public static IValueConverter Converter = TableLayoutConverter;

        public static ICssValue InitialValue = InitialValues.TableLayoutDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
