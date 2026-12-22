namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundClipDeclaration
    {
        public static String Name = PropertyNames.BackgroundClip;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Background,
        };

        public static IValueConverter Converter = BackgroundClipConverter.FromList();

        public static ICssValue InitialValue = InitialValues.BackgroundClipDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
