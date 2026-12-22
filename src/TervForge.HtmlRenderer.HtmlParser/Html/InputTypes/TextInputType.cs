namespace TervForge.HtmlRenderer.HtmlParser.Html.InputTypes
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using System;

    class TextInputType : BaseInputType
    {
        #region ctor

        public TextInputType(IHtmlInputElement input, String name)
            : base(input, name, validate: true)
        {
        }

        #endregion

        #region Methods

        public override ValidationErrors Check(IValidityState current)
        {
            var result = GetErrorsFrom(current);

            if (IsInvalidPattern(Input.Pattern, Input.Value ?? String.Empty))
            {
                result |= ValidationErrors.PatternMismatch;
            }

            return result;
        }

        public override void ConstructDataSet(FormDataSet dataSet)
        {
            base.ConstructDataSet(dataSet);
            var dirname = Input.GetAttribute(null, AttributeNames.DirName);

            if (dirname is { Length: > 0 })
            {
                dataSet.Append(dirname, Input.Direction?.ToLowerInvariant()!, "Direction");
            }
        }

        #endregion
    }
}
