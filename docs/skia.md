# Standalone Skia rendering

Use `TervForge.HtmlRenderer.Skia` in a .NET 10 console, service or desktop project for the original AngleSharp.Renderer workflow. Parse an AngleSharp document with CSS enabled, configure the renderer and render to PNG or pixels. The Skia package depends on the core package.

```powershell
dotnet add package TervForge.HtmlRenderer.Skia --version 0.11.7
```

Use a NuGet feed containing the packages or build them locally with `dotnet pack TervForge.HtmlRenderer.slnx`.

```csharp
using TervForge.HtmlRenderer.HtmlParser;
using TervForge.HtmlRenderer.CssParser;
using TervForge.HtmlRenderer;
using TervForge.HtmlRenderer.Skia;
using TervForge.HtmlRenderer.Skia.Skia;

RendererServices.Configure(
    new SkiaRenderBackend(),
    new SkiaTextMeasurer(),
    new SkiaRenderAssetLoader());

var device = new DefaultRenderDevice
{
    ViewPortWidth = 800,
    ViewPortHeight = 480,
    FontSize = 16
};
var configuration = Configuration.Default.WithCss().WithRendering().WithRenderDevice(device);
var context = BrowsingContext.New(configuration);
var document = await context.OpenAsync(request => request.Content("""
    <!doctype html>
    <style>body { font: 20px sans-serif; color: #24345c; }</style>
    <h1>Hello from Skia</h1>
    """));

var image = new HtmlRenderer().RenderToPng(document, device);
await File.WriteAllBytesAsync("page.png", image.Data);
```

Register the backend once at application startup. `WithRendering()` adds the Canvas and image services to the browsing context. For external images or stylesheets, configure an AngleSharp resource loader, give the document an address and wait for resources before rendering. Provide a requester for any host-specific schemes.

When migrating existing code, update imports to `TervForge.HtmlRenderer*` and register Skia before using the default constructor or document rendering extensions. The fork preserves the document-to-image workflow. Existing binaries require rebuilding, and exact pixels can vary with Skia and the platform.

See [text, fonts and snapshot testing](general/01-Basics.md) and [interactive frames](general/02-Interactivity.md).
