namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom;

using TervForge.HtmlRenderer.HtmlParser.Dom;
using System;

/// <summary>
/// Represents the HTML selectedcontent element.
/// </summary>
sealed class HtmlSelectedContentElement : HtmlElement
{
    #region ctor

    public HtmlSelectedContentElement(Document owner, String? prefix = null)
        : base(owner, TagNames.SelectedContent, prefix)
    {
    }

    #endregion
}
