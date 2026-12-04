using System.Runtime.InteropServices;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// The subset of EGL used to open a desktop OpenGL context, either on an offscreen buffer or on a
/// native window.
/// </summary>
internal static partial class Egl
{
    public const int Success = 0x3000;
    public const int None = 0x3038;

    public const int SurfaceType = 0x3033;
    public const int PbufferBit = 0x0001;
    public const int WindowBit = 0x0004;

    public const int RenderableType = 0x3040;
    public const int OpenGlBit = 0x0008;

    public const int RedSize = 0x3024;
    public const int GreenSize = 0x3023;
    public const int BlueSize = 0x3022;
    public const int AlphaSize = 0x3021;
    public const int DepthSize = 0x3025;

    public const int Width = 0x3057;
    public const int Height = 0x3056;

    public const int OpenGlApi = 0x30A2;
    public const int ContextMajorVersion = 0x3098;
    public const int ContextMinorVersion = 0x30FB;
    public const int ContextOpenGlProfileMask = 0x30FD;
    public const int ContextOpenGlCoreProfileBit = 0x0001;

    public const int PlatformX11Khr = 0x31D5;
    public const int PlatformSurfacelessMesa = 0x31DD;

    [LibraryImport("libEGL.so.1", EntryPoint = "eglGetDisplay")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr GetDisplay(IntPtr nativeDisplay);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglGetPlatformDisplay")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr GetPlatformDisplay(int platform, IntPtr nativeDisplay, IntPtr attributeList);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglInitialize")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int Initialize(IntPtr display, out int major, out int minor);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglBindAPI")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial void BindApi(int api);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglChooseConfig")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int ChooseConfig(IntPtr display, ReadOnlySpan<int> attributeList, out IntPtr config, int configSize, out int configCount);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglCreateContext")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr CreateContext(IntPtr display, IntPtr config, IntPtr shareContext, ReadOnlySpan<int> attributeList);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglCreatePbufferSurface")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr CreatePbufferSurface(IntPtr display, IntPtr config, ReadOnlySpan<int> attributeList);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglCreateWindowSurface")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr CreateWindowSurface(IntPtr display, IntPtr config, IntPtr nativeWindow, ReadOnlySpan<int> attributeList);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglMakeCurrent")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int MakeCurrent(IntPtr display, IntPtr drawSurface, IntPtr readSurface, IntPtr context);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglSwapBuffers")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial void SwapBuffers(IntPtr display, IntPtr surface);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglDestroySurface")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial void DestroySurface(IntPtr display, IntPtr surface);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglDestroyContext")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial void DestroyContext(IntPtr display, IntPtr context);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglTerminate")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial void Terminate(IntPtr display);

    [LibraryImport("libEGL.so.1", EntryPoint = "eglGetError")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial int GetError();

    [LibraryImport("libEGL.so.1", EntryPoint = "eglGetProcAddress", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    public static partial IntPtr GetProcAddress(string procedureName);
}
