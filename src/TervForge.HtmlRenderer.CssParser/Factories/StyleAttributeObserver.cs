#nullable disable
﻿namespace TervForge.HtmlRenderer.CssParser
{
    using TervForge.HtmlRenderer.CssParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Svg.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class StyleAttributeObserver : IAttributeObserver
    {
        void IAttributeObserver.NotifyChange(IElement host, String name, String value)
        {
            if (name.Is(AttributeNames.Style) && (host is IHtmlElement || host is ISvgElement))
            {
                host.UpdateStyle(value);
            }
        }
    }
}
