# TervForge HTML Renderer

HTML and CSS layout and rendering for .NET 10.

TervForge HTML Renderer is a fork of [AngleSharp.Renderer](https://github.com/AngleSharp/AngleSharp.Renderer). The original copyright and MIT license are preserved in [LICENSE](LICENSE).

| Package | Use |
| --- | --- |
| `TervForge.HtmlRenderer` | HTML/CSS layout and backend-neutral display lists |
| `TervForge.HtmlRenderer.Skia` | Standalone PNG and pixel rendering, SVG, Canvas and text shaping |
| `TervForge.HtmlRenderer.Avalonia` | Avalonia controls backed by the Skia compositor |

Choose the [standalone Skia guide](docs/skia.md) for the original AngleSharp.Renderer workflow or the [Avalonia integration guide](docs/avalonia.md) for an application UI. See the [documentation index](docs/README.md) for renderer reference material.

## Build

```powershell
dotnet build TervForge.HtmlRenderer.slnx
dotnet test TervForge.HtmlRenderer.slnx
dotnet pack TervForge.HtmlRenderer.slnx
```
