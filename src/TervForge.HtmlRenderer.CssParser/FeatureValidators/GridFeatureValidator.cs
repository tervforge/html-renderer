namespace TervForge.HtmlRenderer.CssParser.FeatureValidators
{
    using TervForge.HtmlRenderer.CssParser.Converters;
    using TervForge.HtmlRenderer.CssParser.Dom;
    using System;
    using static ValueConverters;

    sealed class GridFeatureValidator : IFeatureValidator
    {
        public Boolean Validate(IMediaFeature feature, IRenderDevice renderDevice)
        {
            var grid = BinaryConverter.Convert(feature);

            if (grid != null)
            {
                var desired = grid.AsBoolean();
                var available = renderDevice.IsGrid;
                return desired == available;
            }

            return false;
        }
    }
}
