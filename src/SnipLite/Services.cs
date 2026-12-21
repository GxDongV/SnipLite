using System.Drawing.Imaging;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace SnipLite;

internal static partial class Services
{
    /// <summary>Local OCR; failures are logged and rethrown, while user cancellation propagates without error logging.</summary>
    public static async Task<OcrDocument> RecognizeTextAsync(Bitmap bitmap, OcrModelKind model, CancellationToken cancellationToken = default)
    {
        try { return await SimdOcr.RecognizeAsync(bitmap, model, cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            AppLog.Write("文字识别失败", ex);
            throw;
        }
    }

    // Adjacent tiles overlap so a line crossing a boundary can be read in full.
    // Each glyph belongs to the tile containing its center in the non-overlapping core.
    internal static async Task<OcrDocument> ReadImageTextAsync(Bitmap image, OcrModelKind model, CancellationToken token)
    {
        const int stride = 3072;
        const int overlap = 128;
        if (image.Height <= 4096) return await RecognizeTextAsync(image, model, token);
        var characters = new List<RecognizedCharacter>();
        for (var y = 0; y < image.Height; y += stride)
        {
            token.ThrowIfCancellationRequested();
            var top = Math.Max(0, y - overlap);
            var bottom = Math.Min(image.Height, y + stride + overlap);
            using var tile = image.Clone(new Rectangle(0, top, image.Width, bottom - top), PixelFormat.Format32bppArgb);
            var part = await RecognizeTextAsync(tile, model, token);
            var first = true;
            foreach (var character in part.Characters)
            {
                var bounds = character.Bounds;
                bounds.Offset(0, top);
                var center = bounds.Y + bounds.Height / 2;
                if (center < y || center >= y + stride) continue;
                var prefix = first && characters.Count > 0 ? Environment.NewLine : character.Prefix;
                characters.Add(character with { Bounds = bounds, Prefix = prefix });
                first = false;
            }
        }
        return OcrDocument.FromCharacters(characters);
    }

    public static string? DecodeQr(Bitmap bitmap)
    {
        try
        {
            var reader = new BarcodeReader
            {
                AutoRotate = true,
                Options = new DecodingOptions
                {
                    TryHarder = true,
                    TryInverted = true
                }
            };

            return reader.Decode(bitmap)?.Text;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>PNG, or JPEG with the configured quality (the default encoder uses 75).</summary>
    public static void SaveImage(Bitmap image, string path, bool jpeg, int quality = 92)
    {
        if (!jpeg)
        {
            image.Save(path, ImageFormat.Png);
            return;
        }

        var encoder = ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(codec => codec.FormatID == ImageFormat.Jpeg.Guid);

        if (encoder is null)
        {
            image.Save(path, ImageFormat.Jpeg);
            return;
        }

        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Clamp(quality, 30, 100));
        image.Save(path, encoder, parameters);
    }
}
