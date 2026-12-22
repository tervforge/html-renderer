namespace TervForge.HtmlRenderer.HtmlParser.Html.InputTypes
{
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    class ButtonInputType : BaseInputType
    {
        #region ctor

        public ButtonInputType(IHtmlInputElement input, String name)
            : base(input, name, validate: false)
        {
        }

        #endregion

        #region Methods

        public override Boolean IsAppendingData(IHtmlElement submitter)
        {
            return !Name.Is(InputTypeNames.Reset) || Object.ReferenceEquals(submitter, Input);
        }

        #endregion
    }
}
