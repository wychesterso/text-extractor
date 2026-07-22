using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Windows;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Clipboard = System.Windows.Clipboard;

namespace TextExtractor;

public enum OcrFormatMode
{
    CleanRawText,
    SingleLine,
    TableOrCode
}

public sealed class OcrProcessingService
{
    public async Task<string> ProcessAsync(Rectangle screenRegion, OcrFormatMode formatMode,
        CancellationToken cancellationToken = default)
    {
        if (screenRegion.Width <= 0 || screenRegion.Height <= 0)
            return string.Empty;

        var text = await Task.Run(() => RecognizeAsync(screenRegion, formatMode, cancellationToken), cancellationToken);

        if (!string.IsNullOrWhiteSpace(text))
            await CopyToClipboardAsync(text, cancellationToken);

        return text;
    }

    private static async Task CopyToClipboardAsync(string text, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => Clipboard.SetText(text, System.Windows.TextDataFormat.UnicodeText));
                return;
            }
            catch (ExternalException)
            {
                // Some clipboard owners briefly deny access, even after accepting the data.
                var alreadyCopied = await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => Clipboard.ContainsText() && Clipboard.GetText() == text);
                if (alreadyCopied)
                    return;

                if (attempt == 4)
                    throw;
                await Task.Delay(50 * (attempt + 1), cancellationToken);
            }
        }
    }

    private static async Task<string> RecognizeAsync(Rectangle region, OcrFormatMode formatMode,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(region.Left, region.Top, 0, 0, bitmap.Size,
                CopyPixelOperation.SourceCopy);
        }

        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[Math.Abs(data.Stride) * bitmap.Height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            using var softwareBitmap = await CreateSoftwareBitmapAsync(bytes, bitmap.Width, bitmap.Height,
                Math.Abs(data.Stride), cancellationToken);
            var engine = OcrEngine.TryCreateFromUserProfileLanguages()
                ?? throw new InvalidOperationException("No Windows OCR language is installed.");
            var result = await engine.RecognizeAsync(softwareBitmap);
            return Format(result, formatMode);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static async Task<SoftwareBitmap> CreateSoftwareBitmapAsync(byte[] source, int width, int height,
        int stride, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var packed = source;
        if (stride != width * 4)
        {
            packed = new byte[width * height * 4];
            for (var row = 0; row < height; row++)
                System.Buffer.BlockCopy(source, row * stride, packed, row * width * 4, width * 4);
        }

        var buffer = new Windows.Storage.Streams.Buffer((uint)packed.Length);
        buffer.Length = (uint)packed.Length;
        await buffer.AsStream().WriteAsync(packed, cancellationToken);
        return SoftwareBitmap.CreateCopyFromBuffer(buffer, BitmapPixelFormat.Bgra8,
            width, height, BitmapAlphaMode.Ignore);
    }

    private static string Format(OcrResult result, OcrFormatMode formatMode)
    {
        var lines = result.Lines.Select(line => line.Words.Select(word => word.Text).ToArray()).ToArray();
        if (formatMode == OcrFormatMode.SingleLine)
        {
            var text = string.Join(" ", lines.Select(line => string.Join(" ", line))).Trim();
            return text.Replace("- ", string.Empty, StringComparison.Ordinal);
        }

        if (formatMode == OcrFormatMode.TableOrCode)
            return FormatSpatially(result);

        return string.Join(Environment.NewLine, lines.Select(line => string.Join(" ", line))).Trim();
    }

    private static string FormatSpatially(OcrResult result)
    {
        var output = new StringBuilder();
        foreach (var line in result.Lines)
        {
            var words = line.Words.ToArray();
            for (var index = 0; index < words.Length; index++)
            {
                if (index > 0)
                {
                    var gap = words[index].BoundingRect.Left - words[index - 1].BoundingRect.Right;
                    output.Append(gap > words[index - 1].BoundingRect.Height * 0.8 ? "\t" : " ");
                }
                output.Append(words[index].Text);
            }
            output.AppendLine();
        }
        return output.ToString().TrimEnd();
    }
}
