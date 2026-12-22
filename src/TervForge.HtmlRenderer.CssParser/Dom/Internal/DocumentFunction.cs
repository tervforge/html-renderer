namespace TervForge.HtmlRenderer.CssParser.Dom
{
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;
    using System.IO;

    /// <summary>
    /// Represents a feature expression within a media query.
    /// </summary>
    abstract class DocumentFunction : IDocumentFunction
    {
        #region Fields

        private readonly String _name;
        private readonly String _data;

        #endregion

        #region ctor

        internal DocumentFunction(String name, String data)
        {
            _name = name;
            _data = data;
        }

        #endregion

        #region Properties

        public String Name => _name;

        public String Data => _data;

        #endregion

        #region Methods

        public abstract Boolean Matches(Url url);

        #endregion

        #region String Representation

        public void ToCss(TextWriter writer, IStyleFormatter formatter) => writer.Write(_name.CssFunction(_data.CssString()));

        #endregion
    }
}
