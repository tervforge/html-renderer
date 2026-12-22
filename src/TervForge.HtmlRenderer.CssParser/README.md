# TervForge CSS Parser

A C#/.NET fork of [AngleSharp.Css](https://github.com/AngleSharp/AngleSharp.Css) maintained in the TervForge HTML Renderer repository. The NuGet package is `TervForge.HtmlRenderer.CssParser` and its public namespaces start with `TervForge.HtmlRenderer.CssParser`. It builds for .NET 10.

## Parse a stylesheet

```csharp
using System;
using System.Linq;
using TervForge.HtmlRenderer.CssParser.Dom;
using TervForge.HtmlRenderer.CssParser.Parser;

var parser = new CssParser();
var stylesheet = parser.ParseStyleSheet(".card { display: grid; }");
var rule = stylesheet.Rules.OfType<ICssStyleRule>().Single();

Console.WriteLine(rule.SelectorText);
Console.WriteLine(rule.Style.GetPropertyValue("display"));
```

## Build and test

Run from the repository root.

```sh
dotnet build src/TervForge.HtmlRenderer.CssParser/TervForge.HtmlRenderer.CssParser.csproj
dotnet test tests/TervForge.HtmlRenderer.CssParser.Tests/TervForge.HtmlRenderer.CssParser.Tests.csproj
```

## Upstream and license

The source was imported from [tervforge/css-parser at `d36a85f22`](https://github.com/tervforge/css-parser/tree/d36a85f229904c1ee4a6d9356210289917a5e1bd). See the [imported changelog](CHANGELOG.md), [contributors](CONTRIBUTORS.md), and [MIT license](LICENSE).

The embedded parser keeps the default stylesheet and relative font sizing from before the upstream browser-default stylesheet change. The renderer already supplies its own browser rules, including native form control styling and dark select menus.
