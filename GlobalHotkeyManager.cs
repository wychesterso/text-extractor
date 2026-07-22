using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TextExtractor;

public sealed class GlobalHotkeyManager : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int WmDestroy = 0x0002;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint VkT = 0x54;
    private const uint VkO = 0x4F;
    private const int HotkeyId = 0x544558;

    private readonly HwndSource source;
    private bool registered;

    public event EventHandler? Pressed;

    public GlobalHotkeyManager()
    {
        var parameters = new HwndSourceParameters("TextExtractorHotkey")
        {
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)0x80000000)
        };
        source = new HwndSource(parameters);
        source.AddHook(WndProc);
    }

    public bool Register(bool useWindowsShortcut = true)
    {
        if (registered)
            return true;

        var modifiers = useWindowsShortcut ? ModWin | ModShift : ModControl | ModAlt;
        var key = useWindowsShortcut ? VkT : VkO;
        registered = RegisterHotKey(source.Handle, HotkeyId, modifiers, key);
        return registered;
    }

    public void Dispose()
    {
        if (registered)
        {
            UnregisterHotKey(source.Handle, HotkeyId);
            registered = false;
        }

        source.RemoveHook(WndProc);
        source.Dispatcher.Invoke(() => SendMessage(source.Handle, WmDestroy, IntPtr.Zero, IntPtr.Zero));
        source.Dispose();
        GC.SuppressFinalize(this);
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
}
