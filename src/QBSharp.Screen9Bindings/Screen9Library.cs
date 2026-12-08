using QBSharp.StandardLibrary;
using QBSharp.StandardLibrary.UI;
using Screen9;

namespace QBSharp.Screen9Bindings;

/// <summary>Registers the script namespaces backed by Screen9: <c>Screen</c> (cell canvas) and <c>PC</c> (CGA/EGA/VGA framebuffer).</summary>
public static class Screen9Library
{
    /// <summary>The extensions to pass to <see cref="StandardLibraryHost"/>; the renderer is optional.</summary>
    public static IReadOnlyList<IStandardLibraryExtension> For(ICanvasRenderer? renderer = null) =>
    [
        new Extension("Screen", () => CanvasBindings.Create(renderer)),
        new Extension("PC", () => PCCanvasBindings.Create(renderer)),
    ];

    /// <summary>A <see cref="StandardLibraryHost"/> with the Screen9 namespaces registered.</summary>
    public static StandardLibraryHost CreateHost(StandardLibraryOptions? options = null, ITextUi? ui = null, ICanvasRenderer? renderer = null) =>
        new(options, ui, For(renderer));

    private sealed class Extension(string name, Func<StandardNamespace> create) : IStandardLibraryExtension
    {
        public string Name => name;
        public StandardNamespace Create() => create();
    }
}

