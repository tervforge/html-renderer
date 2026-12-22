namespace TervForge.HtmlRenderer.CssParser.Declarations
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    static class ClipDeclaration
    {
        public static String Name = PropertyNames.Clip;

        public static IValueConverter Converter = Or(ShapeConverter, Auto);

        public static ICssValue InitialValue = InitialValues.ClipDecl;

        public static PropertyFlags Flags = PropertyFlags.Animatable;
    }
}
