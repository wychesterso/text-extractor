using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Windows.Threading;
using Point = System.Windows.Point;
using DrawingRectangle = System.Drawing.Rectangle;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace TextExtractor;

public partial class SelectionOverlayWindow : Window
{
    private readonly TaskCompletionSource<DrawingRectangle?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DispatcherTimer captureTimeout = new() { Interval = TimeSpan.FromSeconds(30) };
    private Point selectionStart;
    private bool selecting;
    private DrawingRectangle? selectedPixels;

    public SelectionOverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => Focus();
        Closed += (_, _) => completion.TrySetResult(null);
        PreviewMouseLeftButtonDown += OnMouseLeftButtonDown;
        PreviewMouseMove += OnMouseMove;
        PreviewMouseLeftButtonUp += OnMouseLeftButtonUp;
        PreviewKeyDown += OnKeyDown;
        captureTimeout.Tick += (_, _) => Complete(null);
    }

    public Task<DrawingRectangle?> CaptureAsync()
    {
        Show();
        Activate();
        OverlayRoot.Focus();
        Keyboard.Focus(OverlayRoot);
        captureTimeout.Start();
        return completion.Task;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var virtualBounds = GetVirtualScreenBounds();
        Left = virtualBounds.Left;
        Top = virtualBounds.Top;
        Width = virtualBounds.Width;
        Height = virtualBounds.Height;
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(NativeWndProc);
        SetWindowPos(handle, HWND_TOPMOST, virtualBounds.Left, virtualBounds.Top,
            virtualBounds.Width, virtualBounds.Height, 0);
        SetForegroundWindow(handle);
        SetFocus(handle);
        Activate();
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        selecting = true;
        selectionStart = e.GetPosition(this);
        SelectionRectangle.Visibility = Visibility.Visible;
        SizeLabel.Visibility = Visibility.Visible;
        CaptureMouse();
        e.Handled = true;
        UpdateSelection(e.GetPosition(this));
    }

    private void OnMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (selecting)
        {
            UpdateSelection(e.GetPosition(this));
            e.Handled = true;
        }
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!selecting)
            return;

        selecting = false;
        ReleaseMouseCapture();
        Mouse.Capture(null);
        UpdateSelection(e.GetPosition(this));
        var selection = ToScreenRectangle(selectionStart, e.GetPosition(this));
        selectedPixels = selection;
        Complete(selection.Width > 0 && selection.Height > 0 ? selection : null);
        e.Handled = true;
    }

    private void OnKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            selecting = false;
            ReleaseMouseCapture();
            Mouse.Capture(null);
            Complete(null);
            e.Handled = true;
        }
    }

    private void UpdateSelection(Point current)
    {
        var x = Math.Min(selectionStart.X, current.X);
        var y = Math.Min(selectionStart.Y, current.Y);
        var width = Math.Abs(current.X - selectionStart.X);
        var height = Math.Abs(current.Y - selectionStart.Y);
        Canvas.SetLeft(SelectionRectangle, x);
        Canvas.SetTop(SelectionRectangle, y);
        SelectionRectangle.Width = width;
        SelectionRectangle.Height = height;
        Canvas.SetLeft(SizeLabel, Math.Max(0, current.X + 10));
        Canvas.SetTop(SizeLabel, Math.Max(0, current.Y + 10));
        var pixels = ToScreenRectangle(selectionStart, current);
        SizeText.Text = $"{pixels.Width} x {pixels.Height}";
    }

    private DrawingRectangle ToScreenRectangle(Point first, Point second)
    {
        var firstScreen = PointToScreen(first);
        var secondScreen = PointToScreen(second);
        return DrawingRectangle.FromLTRB(
            (int)Math.Round(Math.Min(firstScreen.X, secondScreen.X)),
            (int)Math.Round(Math.Min(firstScreen.Y, secondScreen.Y)),
            (int)Math.Round(Math.Max(firstScreen.X, secondScreen.X)),
            (int)Math.Round(Math.Max(firstScreen.Y, secondScreen.Y)));
    }

    private void Complete(DrawingRectangle? result)
    {
        if (!completion.TrySetResult(result))
            return;
        captureTimeout.Stop();
        ReleaseMouseCapture();
        Mouse.Capture(null);
        Hide();
        Close();
    }

    private IntPtr NativeWndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmKeyDown && wParam.ToInt32() == VkEscape)
        {
            Complete(null);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private static DrawingRectangle GetVirtualScreenBounds()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var left = screens.Min(screen => screen.Bounds.Left);
        var top = screens.Min(screen => screen.Bounds.Top);
        var right = screens.Max(screen => screen.Bounds.Right);
        var bottom = screens.Max(screen => screen.Bounds.Bottom);
        return DrawingRectangle.FromLTRB(left, top, right, bottom);
    }

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const int WmKeyDown = 0x0100;
    private const int VkEscape = 0x1B;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y,
        int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);
}
