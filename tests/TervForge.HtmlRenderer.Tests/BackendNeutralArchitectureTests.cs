using TervForge.HtmlRenderer.Rendering;

namespace TervForge.HtmlRenderer.Tests;

public sealed class BackendNeutralArchitectureTests
{
    [Fact]
    public void CoreAssembly_DoesNotReferenceUiOrGraphicsLibraries()
    {
        // Arrange
        var assembly = typeof(DisplayList).Assembly;

        // Act
        var references = assembly.GetReferencedAssemblies();

        // Assert
        Assert.DoesNotContain(references, reference =>
            reference.Name is "Avalonia" or "Avalonia.Base" or "Avalonia.Skia" or "SkiaSharp");
    }

    [Fact]
    public void PublicRenderingContracts_AreDeclaredByCoreAssembly()
    {
        // Arrange
        var coreAssembly = typeof(DisplayList).Assembly;

        // Act / Assert
        Assert.Same(coreAssembly, typeof(IRenderBackend).Assembly);
        Assert.Same(coreAssembly, typeof(IRenderCanvas).Assembly);
        Assert.Same(coreAssembly, typeof(IRasterRenderBackend).Assembly);
        Assert.Same(coreAssembly, typeof(RenderedImage).Assembly);
    }
}

