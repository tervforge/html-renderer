namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class BackgroundAttachmentDeclaration
    {
        public static String Name = PropertyNames.BackgroundAttachment;

        public static String[] Shorthands = new[]
        {
            PropertyNames.Background,
        };

        public static IValueConverter Converter = BackgroundAttachmentConverter.FromList();

        public static ICssValue InitialValue = InitialValues.BackgroundAttachmentDecl;

        public static PropertyFlags Flags = PropertyFlags.None;
    }
}
