# TervForge HTML Parser

A C#/.NET fork of [AngleSharp](https://github.com/AngleSharp/AngleSharp) maintained in the TervForge HTML Renderer repository. The NuGet package is `TervForge.HtmlRenderer.HtmlParser` and its public namespaces start with `TervForge.HtmlRenderer.HtmlParser`. It builds for .NET 10.

## Parse an HTML document

```csharp
using System;
using TervForge.HtmlRenderer.HtmlParser.Html.Parser;

var parser = new HtmlParser();
using var document = parser.ParseDocument("""
    <!doctype html>
    <title>Example</title>
    <main><h1>Hello from TervForge</h1></main>
    """);

Console.WriteLine(document.QuerySelector("main > h1")?.TextContent);
```

## Build and test

Run from the repository root.

```sh
dotnet build src/TervForge.HtmlRenderer.HtmlParser/TervForge.HtmlRenderer.HtmlParser.csproj
dotnet test tests/TervForge.HtmlRenderer.HtmlParser.Tests/TervForge.HtmlRenderer.HtmlParser.Tests.csproj
```

Tests that need public sites are skipped, also in CI. Set `HTML_PARSER_NETWORK_TESTS=1` to run them.

## Upstream and license

The source was imported from [tervforge/html-parser at `593f58b37`](https://github.com/tervforge/html-parser/tree/593f58b377f1e05d7f6185ec9e7f88303c585be4). See the [imported changelog](CHANGELOG.md), [contributors](CONTRIBUTORS.md), and [MIT license](LICENSE).
