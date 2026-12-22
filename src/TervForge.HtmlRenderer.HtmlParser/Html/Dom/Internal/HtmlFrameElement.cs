namespace TervForge.HtmlRenderer.HtmlParser.Html.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using Construction;

    /// <summary>
    /// Represents the HTML frame element.
    /// </summary>
    sealed class HtmlFrameElement : HtmlFrameElementBase, IConstructableFrameElement
    {
        #region ctor

        public HtmlFrameElement(Document owner, String? prefix = null)
            : base(owner, TagNames.Frame, prefix, NodeFlags.SelfClosing)
        {
        }

        #endregion

        #region Properties

        public Boolean NoResize
        {
            get => this.GetOwnAttribute(AttributeNames.NoResize).ToBoolean(false);
            set => this.SetOwnAttribute(AttributeNames.NoResize, value.ToString());
        }

        #endregion
    }
}
