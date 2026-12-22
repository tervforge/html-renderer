namespace TervForge.HtmlRenderer.HtmlParser.Html.LinkRels
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Io.Processors;
    using System.Threading.Tasks;

    class StyleSheetLinkRelation : BaseLinkRelation
    {
        #region ctor

        public StyleSheetLinkRelation(IHtmlLinkElement link)
            : base(link, new StyleSheetRequestProcessor(link.Owner!.Context, link))
        {
        }

        #endregion

        #region Properties

        public IStyleSheet? Sheet => (Processor as StyleSheetRequestProcessor)?.Sheet;

        #endregion

        #region Methods

        public override async Task LoadAsync()
        {
            if (Url != null)
            {
                var request = Link.CreateRequestFor(Url);
                await Processor.ProcessAsync(request).ConfigureAwait(false)!;
            }
        }

        #endregion
    }
}
