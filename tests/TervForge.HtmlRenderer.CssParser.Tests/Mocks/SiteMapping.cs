#nullable disable
namespace TervForge.HtmlRenderer.CssParser.Tests.Mocks
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Xml.Linq;

    sealed class SiteMapping
    {
        private readonly String _fileName;
        private readonly XDocument _xml;

        public SiteMapping(String fileName)
        {
            _fileName = fileName;
            _xml = File.Exists(fileName) ? XDocument.Load(fileName) : new XDocument(new XElement("entries"));
        }

        public String this[String url]
        {
            get
            {
                return _xml.Root.Elements("entry").FirstOrDefault(entry => (String)entry.Attribute("url") == url)?.Value;
            }
        }

        public Boolean Contains(String url) => this[url] != null;

        public void Add(String url, String fileName)
        {
            if (Contains(url) == false)
            {
                _xml.Root.Add(new XElement("entry", new XAttribute("url", url), fileName));
                _xml.Save(_fileName);
            }
        }
    }
}
