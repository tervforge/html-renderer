namespace TervForge.HtmlRenderer.HtmlParser.Tests.Mocks
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Media;
    using System;

    class MockImageInfo : IImageInfo
    {
        public Int32 Width { get; set; }

        public Int32 Height { get; set; }

        public Url Source
        {
            get;
            set;
        }
    }
}
