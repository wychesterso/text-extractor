using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace TextExtractor;

public partial class MainWindow : Window
{
    private readonly GlobalHotkeyManager hotkeyManager;
    private readonly OcrProcessingService ocrService = new();
    private readonly Forms.NotifyIcon trayIcon;
    private readonly Icon trayIconImage;
    private bool shuttingDown;

    public MainWindow()
    {
        InitializeComponent();
        hotkeyManager = new GlobalHotkeyManager();
        hotkeyManager.Pressed += (_, _) => _ = CaptureRegionAsync();
        hotkeyManager.Register();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Capture Region", null, async (_, _) => await CaptureRegionAsync());
        menu.Items.Add("History", null, (_, _) => System.Windows.MessageBox.Show("History is not configured yet.", "Text Extractor"));
        menu.Items.Add("Settings", null, (_, _) => System.Windows.MessageBox.Show("Settings are not configured yet.", "Text Extractor"));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => System.Windows.Application.Current.Shutdown());

        trayIconImage = CreateTrayIcon();
        trayIcon = new Forms.NotifyIcon
        {
            Icon = trayIconImage,
            Text = "Text Extractor",
            ContextMenuStrip = menu,
            Visible = true
        };
        trayIcon.DoubleClick += async (_, _) => await CaptureRegionAsync();
        Closing += OnClosing;
    }

    private async Task CaptureRegionAsync()
    {
        if (shuttingDown)
            return;

        var overlay = new SelectionOverlayWindow();
        var region = await overlay.CaptureAsync();
        if (region is null)
            return;

        try
        {
            var text = await ocrService.ProcessAsync(region.Value, OcrFormatMode.CleanRawText);
            if (!string.IsNullOrWhiteSpace(text))
                trayIcon.ShowBalloonTip(1800, "Text Extractor", "Text copied to clipboard", Forms.ToolTipIcon.Info);
        }
        catch (Exception exception)
        {
            trayIcon.ShowBalloonTip(2500, "Text Extractor", exception.Message, Forms.ToolTipIcon.Error);
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!shuttingDown)
        {
            shuttingDown = true;
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayIconImage.Dispose();
            hotkeyManager.Dispose();
        }
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var background = new SolidBrush(Color.FromArgb(15, 118, 110)))
        using (var textBrush = new SolidBrush(Color.White))
        using (var font = new System.Drawing.Font("Segoe UI", 18, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);
            graphics.FillEllipse(background, 1, 1, 30, 30);
            graphics.DrawString("T", font, textBrush, 8, 5);
        }

        var handle = bitmap.GetHicon();
        try
        {
            return (Icon)System.Drawing.Icon.FromHandle(handle).Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);
}
