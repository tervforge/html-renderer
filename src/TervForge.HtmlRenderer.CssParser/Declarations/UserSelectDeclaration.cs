namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class UserSelectDeclaration
    {
        public static String Name = PropertyNames.UserSelect;

        public static IValueConverter Converter = UserSelectConverter;

        public static ICssValue InitialValue = InitialValues.UserSelectDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
