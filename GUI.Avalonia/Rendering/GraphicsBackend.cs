using System.Runtime.InteropServices;

namespace GUI.Avalonia.Rendering;

/// <summary>
/// The graphics API the renderer runs on.
/// </summary>
enum GraphicsBackend
{
    OpenGl,
    Vulkan,
}

/// <summary>
/// Configures the driver before any graphics context exists.
/// </summary>
/// <remarks>
/// The renderer is OpenGL 4.6, so the Vulkan path is Mesa's Zink, which implements OpenGL on top of
/// Vulkan instead of speaking Vulkan needs of the renderer. A native Vulkan backend is separate work.
/// </remarks>
static class GraphicsBackendSetup
{
    /// <summary>Whether a Vulkan loader for Zink to sit on can be found.</summary>
    public static bool VulkanAvailable => NativeLibrary.TryLoad("libvulkan.so.1", out _);

    public static void Apply(GraphicsBackend backend)
    {
        if (backend == GraphicsBackend.OpenGl)
        {
            return;
        }

        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException("The Vulkan backend is only wired up on Linux.");
        }

        if (!VulkanAvailable)
        {
            throw new InvalidOperationException("--renderer=vulkan needs libvulkan.so.1, which is not installed.");
        }

        // Read by the Mesa loader when the context is created, which happens after this
        Environment.SetEnvironmentVariable("MESA_LOADER_DRIVER_OVERRIDE", "zink");
        Environment.SetEnvironmentVariable("__GLX_VENDOR_LIBRARY_NAME", "mesa");
    }
}
