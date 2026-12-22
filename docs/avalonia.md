# Avalonia integration

The HTML controls require the Avalonia Skia compositor. Use a .NET 10 application on Avalonia 12.1.6 and keep the Avalonia packages in the application on the same version. The adapter depends on the renderer core and includes its own internal build of the Skia drawing implementation. The standalone Skia package is optional for applications that also need its API.

```powershell
dotnet add package TervForge.HtmlRenderer.Avalonia --version 0.11.7
```

Use a NuGet feed containing the packages or build them locally with `dotnet pack TervForge.HtmlRenderer.slnx`. Register the backend at application startup with `AvaloniaRendererComposition.Configure()`.

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:html="clr-namespace:TervForge.HtmlRenderer.Avalonia;assembly=TervForge.HtmlRenderer.Avalonia"
        Width="800" Height="500">
    <html:HtmlPanel Text="{ReflectionBinding OutputHtml}"
                    Background="White"
                    Padding="8"
                    BaseStylesheet="body { font-family: sans-serif; }" />
</Window>
```

`HtmlPanel` provides vertical scrolling. `HtmlLabel` displays HTML without scrollbars. `AvaloniaHtmlRenderer` is the lower-level surface with an `Html` property and a `BaseUri` for relative resources. Give it a viewport through your host layout. HTML set through `Text` or `Html` is parsed, and its resources loaded, off the UI thread: the control shows it once it is ready.

For streaming output, set `HtmlPanel.Document` to a parsed `HtmlDocument` and call `RefreshDocument()` after each batch of DOM mutations on the UI thread. Configure the AngleSharp document with CSS and a `DefaultRenderDevice` for selection and link hit testing. Call `ScrollToEnd()` after layout updates the scroll extent. The panel currently builds layout for the full document and Skia skips eligible offscreen paint commands.

A host that runs the page's scripts on a thread of its own holds `document.Context.GetDocumentLock()` for each script turn, and lets go of it while the turn waits for the UI thread (e.g. for a dialog). The renderer lays the page out and reads its layout under the same lock, and the control makes its next frame once the turn has ended.

`HtmlPanel` supports pointer selection, Ctrl/Cmd+A and Ctrl/Cmd+C. Use `SelectedText` or `CopyAsync()` in host commands. Handle `LinkClicked` to route the link through the application. Its `Event.Link` contains the href from the document.

When migrating from Invoklet, update the assembly and namespace in XAML and C#. Verify the APIs your application uses. The full legacy `HtmlContainer` and `HtmlRender` APIs are still pending.

Run the streaming table demo from the workspace root:

```powershell
dotnet run --project projects/kadoty/src/Kadoty/Kadoty.csproj -- --streaming-table
```
