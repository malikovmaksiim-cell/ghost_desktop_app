using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using PixelPoint = System.Drawing.Point;
using Point = System.Windows.Point;

namespace GhostDesktop;

internal sealed class Settings
{
    private static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GhostDesktop", "settings.json");
    public int Size { get; set; } = 1;
    public int Color { get; set; }
    public bool WalkWindows { get; set; } = true;
    public bool Locked { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    internal double Factor => Size switch { 0 => .74, 2 => 1.32, _ => 1 };
    internal static Settings Read()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileName)) ?? new Settings();
            s.Size = Math.Clamp(s.Size, 0, 2);
            s.Color = Math.Clamp(s.Color, 0, 3);
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { return new Settings(); }
    }

    internal void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllText(FileName, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { /* Continue with per-session settings on a read-only profile. */ }
    }
}

internal static class Desktop
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { internal uint Size, Tick; }

    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out PixelPoint p);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Bounds r);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int key, out Bounds r, int size);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr hwnd, int field);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(IntPtr hwnd, int field, int value);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(PixelPoint point, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

    internal static Point Cursor => GetCursorPos(out var p) ? new Point(p.X,p.Y) : new Point();
    internal static double Idle()
    {
        LastInput input = new() { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref input) ? unchecked((uint)Environment.TickCount - input.Tick) / 1000d : 0;
    }

    internal static Rect? Foreground(IntPtr pet)
    {
        var handle = GetForegroundWindow();
        if (handle == IntPtr.Zero || handle == pet || !IsWindowVisible(handle) || IsZoomed(handle) || IsIconic(handle))
            return null;
        const int ExtendedFrameBounds = 9;
        if (DwmGetWindowAttribute(handle, ExtendedFrameBounds, out var r, Marshal.SizeOf<Bounds>()) != 0 &&
            !GetWindowRect(handle, out r)) return null;
        return new Rect(new Point(r.Left,r.Top),new Point(r.Right,r.Bottom));
    }

    internal static Stage GetStage(Point near, double factor, Rect? frame = null)
    {
        var point = new PixelPoint((int)near.X,(int)near.Y);
        var bounds = Screen.FromPoint(point).WorkingArea;
        var area = new Rect(bounds.X,bounds.Y,bounds.Width,bounds.Height);
        double dpi = GetDpiForMonitor(MonitorFromPoint(point,2),0,out uint x,out _) == 0 ? x/96d : 1;
        double scale = dpi * factor;
        return new Stage(area,scale,frame is Rect r ? Stage.Perch(area,r,scale) : null);
    }

    internal static void NoActivation(IntPtr handle)
    {
        const int ExStyle = -20, NoActivate = 0x08000000, ToolWindow = 0x80;
        SetWindowLongW(handle, ExStyle, GetWindowLongW(handle,ExStyle) | NoActivate | ToolWindow);
    }

    internal static void Move(IntPtr handle, int x, int y)
    {
        // Keep Z order and focus unchanged.
        SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, 0x0015);
    }

    internal static void PlaceMenu(Window window, Point anchor, double factor)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        Stage s = GetStage(anchor, 1);
        double width = window.Width*s.Scale, height = window.Height*s.Scale;
        double x = anchor.X + 69*s.Scale*factor;
        if (x + width > s.Area.Right) x = anchor.X - width - 69*s.Scale*factor;
        x = Math.Clamp(x, s.Area.Left, Math.Max(s.Area.Left, s.Area.Right-width));
        double y = Math.Clamp(anchor.Y-height+12*s.Scale,s.Area.Top, Math.Max(s.Area.Top,s.Area.Bottom-height));
        Move(handle, (int)x,(int)y);
    }
}
