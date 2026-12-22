namespace TervForge.HtmlRenderer.CssParser.Dom.Events
{
    using TervForge.HtmlRenderer.HtmlParser.Common;
    using TervForge.HtmlRenderer.CssParser.Parser;
    using TervForge.HtmlRenderer.HtmlParser.Dom;
    using TervForge.HtmlRenderer.HtmlParser.Dom.Events;
    using TervForge.HtmlRenderer.HtmlParser.Text;
    using System;

    /// <summary>
    /// The event that is published in case of an CSS parse error.
    /// </summary>
    public class CssErrorEvent : Event
    {
        #region Fields

        private readonly CssParseError _code;
        private readonly TextPosition _position;

        #endregion

        #region ctor

        /// <summary>
        /// Creates a new CssParseErrorEvent event.
        /// </summary>
        /// <param name="code">The provided error code.</param>
        /// <param name="position">The position in the source.</param>
        /// 
        public CssErrorEvent(CssParseError code, TextPosition position)
            : base(EventNames.Error)
        {
            _code = code;
            _position = position;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the position of the error.
        /// </summary>
        public TextPosition Position => _position;

        /// <summary>
        /// Gets the provided error code.
        /// </summary>
        public Int32 Code => _code.GetCode();

        /// <summary>
        /// Gets the associated error message.
        /// </summary>
        public String Message => _code.GetMessage();

        #endregion
    }
}
