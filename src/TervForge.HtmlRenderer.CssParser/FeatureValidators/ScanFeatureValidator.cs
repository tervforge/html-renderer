namespace TervForge.HtmlRenderer.CssParser.FeatureValidators
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    sealed class ScanFeatureValidator : IFeatureValidator
    {
        public Boolean Validate(IMediaFeature feature, IRenderDevice renderDevice)
        {
            var interlace = ScanModeConverter.Convert(feature);

            if (interlace != null)
            {
                var desired = interlace.Is(CssKeywords.Interlace);
                var available = renderDevice.IsInterlaced;
                return desired == available;
            }

            return false;
        }
    }
}
