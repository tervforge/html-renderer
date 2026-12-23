# TervForge HTML Renderer

HTML and CSS layout and rendering for .NET 10.

TervForge HTML Renderer is a fork of [AngleSharp.Renderer](https://github.com/AngleSharp/AngleSharp.Renderer). The original copyright and MIT license are preserved in [LICENSE](LICENSE).

| Package | Use |
| --- | --- |
| `TervForge.HtmlRenderer` | HTML/CSS layout and backend-neutral display lists |
| `TervForge.HtmlRenderer.Skia` | Standalone PNG and pixel rendering, SVG, Canvas and text shaping |
| `TervForge.HtmlRenderer.Avalonia` | Avalonia controls backed by the Skia compositor |
| `TervForge.HtmlRenderer.HtmlParser` | HTML parser, DOM and selector engine used by the renderer |
| `TervForge.HtmlRenderer.CssParser` | CSS parser, CSSOM and cascade used by the renderer |

The renderer and both parsers build together from this repository. The [HTML parser](src/TervForge.HtmlRenderer.HtmlParser/README.md) is a fork of AngleSharp and the [CSS parser](src/TervForge.HtmlRenderer.CssParser/README.md) is a fork of AngleSharp.Css. The parser namespaces are `TervForge.HtmlRenderer.HtmlParser` and `TervForge.HtmlRenderer.CssParser`. Update `using AngleSharp` and `using AngleSharp.Css` when migrating applications to these packages. Referencing a renderer package brings in the parser packages transitively.

When updating an application that added direct NuGet references to `AngleSharp` or `AngleSharp.Css` for the renderer, remove those references so the application uses the renderer's parser assemblies.

Choose the [standalone Skia guide](docs/skia.md) for the original AngleSharp.Renderer workflow or the [Avalonia integration guide](docs/avalonia.md) for an application UI. See the [documentation index](docs/README.md) for renderer reference material.

See the [changelog](docs/CHANGELOG.md) for release notes, parser API changes and migration details.

## Build

```powershell
dotnet build TervForge.HtmlRenderer.slnx
dotnet test TervForge.HtmlRenderer.slnx
dotnet pack TervForge.HtmlRenderer.slnx
```
