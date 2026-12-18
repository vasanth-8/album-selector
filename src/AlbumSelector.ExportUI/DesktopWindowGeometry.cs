using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;

namespace AlbumSelector.ExportUI;

public static class DesktopWindowGeometry
{
    public static bool IsInteractiveMoveOrResize(Window window)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var handle = window.TryGetPlatformHandle();
        if (handle is null || handle.HandleDescriptor != "HWND") return false;
        uint thread = GetWindowThreadProcessId(handle.Handle, out _);
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        return thread != 0 && GetGUIThreadInfo(thread, ref info) && (info.Flags & 2) != 0;
    }

    public static bool CorrectMaximizedFrame(Window window, PixelRect area)
    {
        if (window.WindowState != WindowState.Maximized || !TryReadNativeFrame(window, out var outer) ||
            !TryReadVisibleFrame(window, out var visible) || (FillsArea(area, visible) && IsContained(area, visible))) return false;
        var handle = window.TryGetPlatformHandle()!;
        if (!IsZoomed(handle.Handle)) return false;
        var target = ExpandForInvisibleBorders(area, outer, visible);
        return SetWindowPos(handle.Handle, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, 0x0014);
    }

    public static PixelRect ExpandForInvisibleBorders(PixelRect area, PixelRect outer, PixelRect visible)
    {
        int left = Math.Max(0, visible.X - outer.X), top = Math.Max(0, visible.Y - outer.Y);
        int right = Math.Max(0, outer.Right - visible.Right), bottom = Math.Max(0, outer.Bottom - visible.Bottom);
        return new PixelRect(area.X - left, area.Y - top, area.Width + left + right, area.Height + top + bottom);
    }
    public static bool TryReadVisibleFrame(Window window, out PixelRect bounds)
    {
        bounds = default;
        if (!OperatingSystem.IsWindows()) return false;
        var handle = window.TryGetPlatformHandle();
        if (handle is null || handle.Handle == IntPtr.Zero || !string.Equals(handle.HandleDescriptor, "HWND", StringComparison.OrdinalIgnoreCase)) return false;
        if (DwmGetWindowAttribute(handle.Handle, 9, out var rect, Marshal.SizeOf<NativeRect>()) != 0 || rect.Right <= rect.Left || rect.Bottom <= rect.Top) return false;
        bounds = new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top); return true;
    }

    public static bool FillsArea(PixelRect area, PixelRect frame, int tolerance = 2) =>
        Math.Abs(frame.X - area.X) <= tolerance && Math.Abs(frame.Y - area.Y) <= tolerance &&
        Math.Abs(frame.Right - area.Right) <= tolerance && Math.Abs(frame.Bottom - area.Bottom) <= tolerance;
    public static bool TryReadNativeFrame(Window window, out PixelRect bounds)
    {
        bounds = default;
        if (!OperatingSystem.IsWindows()) return false;
        var handle = window.TryGetPlatformHandle();
        if (handle is null || handle.Handle == IntPtr.Zero || !string.Equals(handle.HandleDescriptor, "HWND", StringComparison.OrdinalIgnoreCase)) return false;
        if (!GetWindowRect(handle.Handle, out var rect) || rect.Right <= rect.Left || rect.Bottom <= rect.Top) return false;
        bounds = new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top); return true;
    }

    public static PixelRect ReadFrame(Window window)
    {
        if (TryReadNativeFrame(window, out var bounds)) return bounds;
        var frame = window.FrameSize ?? window.ClientSize;
        return new PixelRect(window.Position.X, window.Position.Y, (int)Math.Ceiling(frame.Width * window.DesktopScaling), (int)Math.Ceiling(frame.Height * window.DesktopScaling));
    }

    public static bool IsContained(PixelRect area, PixelRect frame) => frame.X >= area.X && frame.Y >= area.Y && frame.Right <= area.Right && frame.Bottom <= area.Bottom;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public NativeRect CaretRect;
    }
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeRect rect, int size);
}
