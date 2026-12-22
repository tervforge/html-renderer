namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class RunningDeclaration
    {
        public static String Name = PropertyNames.Running;

        public static IValueConverter Converter = IdentifierConverter;

        public static ICssValue InitialValue = InitialValues.RunningDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
