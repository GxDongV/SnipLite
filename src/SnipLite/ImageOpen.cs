using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.IO.Pipes;
using System.Text;

namespace SnipLite;

internal static class ImageOpen
{
    internal static readonly string[] Extensions = [".png", ".jpg", ".jpeg"];
    private const int MaxPathBytes = 32767 * 4;
    private static readonly string PipeName = SessionPipeName();

    private static string SessionPipeName()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return $"SnipLite.Images.{process.SessionId}";
    }

    internal static string? Argument(string[] args) => args switch
    {
        ["--open", var path] => Path.GetFullPath(path),
        [var path] when !path.StartsWith("--", StringComparison.Ordinal) => Path.GetFullPath(path),
        _ => null
    };

    internal static Bitmap Load(string path)
    {
        if (!Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException(Plugins.PluginUi.Text("Choose a PNG or JPEG file.", "请选择 PNG 或 JPEG 图片。", "請選擇 PNG 或 JPEG 圖片。"));
        using var stream = File.OpenRead(path);
        using var source = (Bitmap)Image.FromStream(stream, useEmbeddedColorManagement: true, validateImageData: false);
        if ((source.RawFormat.Guid != ImageFormat.Png.Guid && source.RawFormat.Guid != ImageFormat.Jpeg.Guid) ||
            (long)source.Width * source.Height > 32_000_000)
            throw new InvalidDataException(Plugins.PluginUi.Text("Choose a PNG or JPEG up to 32 megapixels.", "请选择不超过 3200 万像素的 PNG 或 JPEG 图片。"));
        const int orientation = 0x112;
        if (source.PropertyIdList.Contains(orientation) && source.GetPropertyItem(orientation)?.Value is { Length: >= 2 } bytes)
        {
            var rotation = BitConverter.ToUInt16(bytes) switch
            {
                2 => RotateFlipType.RotateNoneFlipX, 3 => RotateFlipType.Rotate180FlipNone,
                4 => RotateFlipType.Rotate180FlipX, 5 => RotateFlipType.Rotate90FlipX,
                6 => RotateFlipType.Rotate90FlipNone, 7 => RotateFlipType.Rotate270FlipX,
                8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone
            };
            if (rotation != RotateFlipType.RotateNoneFlipNone) source.RotateFlip(rotation);
        }
        // Decode straight into owned pixels. No Graphics/GetHdc transfer or intermediate
        // transparent drawing surface, and the decoder can release the file immediately.
        var bounds = new Rectangle(Point.Empty, source.Size);
        var format = source.RawFormat.Guid == ImageFormat.Jpeg.Guid ? PixelFormat.Format32bppRgb : PixelFormat.Format32bppArgb;
        var result = new Bitmap(bounds.Width, bounds.Height, format);
        try
        {
            var destination = result.LockBits(bounds, ImageLockMode.WriteOnly, format);
            try
            {
                var buffer = new BitmapData { Width = bounds.Width, Height = bounds.Height, PixelFormat = format,
                    Scan0 = destination.Scan0, Stride = destination.Stride };
                var pixels = source.LockBits(bounds, ImageLockMode.ReadOnly | ImageLockMode.UserInputBuffer, format, buffer);
                source.UnlockBits(pixels);
            }
            finally { result.UnlockBits(destination); }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    internal static async Task<bool> ForwardAsync(string path, string? name = null)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            using var pipe = new NamedPipeClientStream(".", name ?? PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
            var payload = Encoding.UTF8.GetBytes(path);
            await pipe.WriteAsync(BitConverter.GetBytes(payload.Length), timeout.Token).ConfigureAwait(false);
            await pipe.WriteAsync(payload, timeout.Token).ConfigureAwait(false);
            var reply = new byte[1];
            await pipe.ReadExactlyAsync(reply, timeout.Token).ConfigureAwait(false);
            return reply[0] == 1;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            AppLog.Write("Cannot forward image to the running instance.", ex);
            return false;
        }
    }

    internal static async Task ListenAsync(Action<string> enqueue, CancellationToken lifetime, string? name = null)
    {
        while (!lifetime.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(name ?? PipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(lifetime).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
                timeout.CancelAfter(TimeSpan.FromSeconds(3));
                var header = new byte[4];
                await pipe.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);
                var length = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (length is <= 0 or > MaxPathBytes) continue;
                var payload = new byte[length];
                await pipe.ReadExactlyAsync(payload, timeout.Token).ConfigureAwait(false);
                var path = Encoding.UTF8.GetString(payload);
                if (!Path.IsPathFullyQualified(path)) continue;
                enqueue(path);
                await pipe.WriteAsync(new byte[] { 1 }, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("Image open request failed.", ex);
                await Task.Delay(300).ConfigureAwait(false);
            }
        }
    }
}
