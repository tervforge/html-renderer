namespace TervForge.HtmlRenderer.CssParser.FeatureValidators
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.CssParser.Values;
    using System;
    using static ValueConverters;

    sealed class ColorIndexFeatureValidator : IFeatureValidator
    {
        public Boolean Validate(IMediaFeature feature, IRenderDevice renderDevice)
        {
            var defaultValue = new CssLengthValue(1.0, CssLengthValue.Unit.None);
            var converter = feature.IsMinimum || feature.IsMaximum ? NaturalIntegerConverter : NaturalIntegerConverter.Option(defaultValue);
            var index = converter.Convert(feature);

            if (index != null)
            {
                var desired = index.AsInt32();
                var available = renderDevice.ColorBits;

                if (feature.IsMaximum)
                {
                    return available <= desired;
                }
                else if (feature.IsMinimum)
                {
                    return available >= desired;
                }

                return desired == available;
            }

            return false;
        }
    }
}
