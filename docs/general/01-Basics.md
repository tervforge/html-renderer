---
title: "Getting Started"
section: "TervForge.HtmlRenderer"
---
# Getting Started

Start with the [standalone Skia guide](../skia.md) or [Avalonia integration guide](../avalonia.md).

## Canvas Support

The renderer can also be configured to expose a basic 2D drawing context for `<canvas>` elements. Register the rendering service once on the browsing context with `Configuration.Default.WithCss().WithRendering()` and then resolve the context through `canvas.GetContext("2d")`.

```cs
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer.HtmlParser.Html.Dom;
using TervForge.HtmlRenderer.Skia;

var context = BrowsingContext.New(Configuration.Default.WithCss().WithRendering());
var document = await context.OpenAsync(request => request.Content("<html><body><canvas width='120' height='80'></canvas></body></html>"));

var canvas = document.QuerySelector("canvas") as IHtmlCanvasElement;
var canvasContext = canvas?.GetContext("2d") as Canvas2DRenderingContext;

canvasContext?.SetFillStyle("#ff0000");
canvasContext?.FillRect(10f, 10f, 80f, 40f);
```

This implementation is intentionally lightweight and bitmap-backed, but it supports common operations such as rectangles, paths, text, clear operations, and save/restore state.

## Text And Fonts

The renderer supports text styling such as font size, weight, italic, alignment, letter and word spacing, `text-transform`, decorations, shadows, `white-space`, `word-break`, `overflow-wrap`, and `text-overflow`.
Inline content is laid out in line boxes, so nested inline elements keep their own styles, share a baseline with the surrounding text, and wrap together with it.

Generic font families like `serif`, `sans-serif`, and `monospace` always map to fonts bundled with the renderer, so they render the same on every machine.
Named families resolve only when installed on the host (or declared via `@font-face`), so prefer generic families when you need predictable output in visual tests.

Text is shaped with HarfBuzz, so kerning and ligatures (`fi`, `fl`) apply, Arabic letters join, and complex scripts such as Devanagari form their conjuncts.
`font-feature-settings`, `font-kerning`, `font-variant-ligatures` and `font-variant-numeric` select the OpenType features of the font; a non-zero `letter-spacing` turns optional ligatures off.
The bundled fonts cover Latin, Greek, Cyrillic, Hebrew and Arabic (DejaVu) and Devanagari (Noto Sans Devanagari, used only as a fallback); other scripts need an installed font or an `@font-face` that covers them.

## Visual Testing

The test suite compares PNG snapshots under `verification-assets/`. Missing baselines fail the test. To accept a new look, review the image a failed test writes to `failure-assets/` and copy it over its baseline.

