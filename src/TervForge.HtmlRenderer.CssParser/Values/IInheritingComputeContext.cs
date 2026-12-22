namespace TervForge.HtmlRenderer.CssParser.Values;

using TervForge.HtmlRenderer.CssParser.Dom;
using System;

interface IInheritingComputeContext
{
    ICssValue? InheritedValue(String name);
}
