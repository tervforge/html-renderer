namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    sealed class IdSelector : ISelector
    {
        private readonly String _id;

        public IdSelector(String id)
        {
            _id = id;
        }

        public Priority Specificity => Priority.OneId;

        public String Text => "#" + CssUtilities.Escape(_id);

        public void Accept(ISelectorVisitor visitor) => visitor.Id(_id);

        public Boolean Match(IElement element, IElement? scope) => element.Id.Is(_id);
    }
}
