namespace TervForge.HtmlRenderer.HtmlParser.Html.InputTypes
{
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using System;

    class SubmitInputType : BaseInputType
    {
        #region ctor

        public SubmitInputType(IHtmlInputElement input, String name)
            : base(input, name, validate: true)
        {
        }

        #endregion

        #region Methods

        public override Boolean IsAppendingData(IHtmlElement submitter)
        {
            return Object.ReferenceEquals(submitter, Input);
        }

        #endregion
    }
}
