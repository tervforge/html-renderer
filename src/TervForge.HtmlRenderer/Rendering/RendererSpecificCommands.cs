namespace TervForge.HtmlRenderer.Rendering;

/// <summary>What an iframe shows inside its viewport.</summary>
public sealed record DrawSubframeCommand(RenderRect Viewport) : RenderCommand
{
    /// <summary>The frame of the nested document, if it has one yet.</summary>
    public RenderedFrame? Frame { get; set; }
}

/// <summary>Starts a selectable text fragment scope.</summary>
internal sealed record PushTextFragmentCommand(HtmlRenderer.TextFragment Fragment) : RenderCommand;

/// <summary>Ends a selectable text fragment scope.</summary>
internal sealed record PopTextFragmentCommand : RenderCommand;

/// <summary>Marks the start of interactive box decorations.</summary>
internal sealed record PaintAnchorCommand(TervForge.HtmlRenderer.HtmlParser.Dom.IElement Element, object Key, RenderRect BorderBox, RenderRect Border, RenderRect Padding, bool FillsTransparentBackground) : RenderCommand;

/// <summary>Marks the end of interactive box decorations.</summary>
internal sealed record PaintAnchorEndCommand : RenderCommand;

/// <summary>Ends a viewport anchor scope.</summary>
public sealed record PopViewportAnchorCommand : RenderCommand;

