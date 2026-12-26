using System.Security.Cryptography;
using System.Text;
using StbImageSharp;
using StbImageWriteSharp;

namespace AutoNexaBackend.Services;

// ImageProcessor: every uploaded picture is DECODED and RE-ENCODED here.
// Why: a file can start like a PNG and hide script/polyglot bytes after
// the picture (penetration test L1). Re-encoding keeps only real pixels,
// so hidden payloads and EXIF/location metadata cannot survive upload.
// It also makes the small list thumbnail (max 800 px wide JPEG) so the
// Cars list never downloads a 5 MB original (performance P-High-2).
// PDFs are truncated after %%EOF and rejected when they carry active
// JavaScript/open-action content. WebP cannot be decoded by the managed
// decoder, so it is size-checked and truncated to its declared RIFF size.
public static class ImageProcessor
{
    private const int MaxDimension = 10000;
    private const long MaxPixels = 40_000_000;
    public const int ThumbMaxWidth = 800;

    public record Result(bool Ok, string Message, byte[] Bytes, string Ext,
        string ContentType, byte[] ThumbBytes, string Sha256);

    private static Result Fail(string message)
        => new(false, message, null, null, null, null, null);

    public static string Sha256Hex(byte[] bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static Result Process(byte[] bytes, bool allowPdf, bool makeThumb)
    {
        if (bytes == null || bytes.Length < 12) return Fail("File is empty or too small.");
        bool isJpeg = bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        bool isPng = bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        bool isWebp = bytes[0] == (byte)'R' && bytes[1] == (byte)'I' &&
            bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
            bytes[8] == (byte)'W' && bytes[9] == (byte)'E' &&
            bytes[10] == (byte)'B' && bytes[11] == (byte)'P';
        bool isPdf = bytes[0] == (byte)'%' && bytes[1] == (byte)'P' &&
            bytes[2] == (byte)'D' && bytes[3] == (byte)'F';

        if (isPdf)
        {
            if (!allowPdf) return Fail("Only real JPG, PNG or WebP pictures are allowed.");
            return ProcessPdf(bytes);
        }
        if (isWebp) return ProcessWebp(bytes);
        if (!isJpeg && !isPng)
            return Fail(allowPdf
                ? "Only real JPG, PNG, WebP or PDF files are allowed."
                : "Only real JPG, PNG or WebP pictures are allowed.");

        ImageResult image;
        try
        {
            var info = ImageInfo.FromStream(new MemoryStream(bytes));
            if (info == null || info.Value.Width <= 0 || info.Value.Height <= 0 ||
                info.Value.Width > MaxDimension || info.Value.Height > MaxDimension ||
                (long)info.Value.Width * info.Value.Height > MaxPixels)
                return Fail("Picture dimensions are too large.");
            image = ImageResult.FromMemory(bytes,
                StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        }
        catch { return Fail("Picture file is damaged or not a real picture."); }
        if (image == null || image.Data == null) return Fail("Picture file is damaged.");

        byte[] rgb = FlattenToRgb(image.Data, image.Width, image.Height);
        byte[] stored = EncodeJpeg(rgb, image.Width, image.Height, 88);
        byte[] thumb = null;
        if (makeThumb && image.Width > ThumbMaxWidth)
        {
            int thumbHeight = Math.Max(1,
                (int)Math.Round(image.Height * (double)ThumbMaxWidth / image.Width));
            byte[] small = ResizeRgb(rgb, image.Width, image.Height, ThumbMaxWidth, thumbHeight);
            thumb = EncodeJpeg(small, ThumbMaxWidth, thumbHeight, 80);
        }
        else if (makeThumb) thumb = stored;
        return new Result(true, "", stored, ".jpg", "image/jpeg", thumb, Sha256Hex(stored));
    }

    private static Result ProcessPdf(byte[] bytes)
    {
        string text = Encoding.Latin1.GetString(bytes);
        int eof = text.LastIndexOf("%%EOF", StringComparison.Ordinal);
        if (eof < 0) return Fail("PDF file is damaged (no end marker).");
        // Active content has no place in a payment proof or dealer document.
        foreach (string marker in new[] { "/JavaScript", "/JS", "/OpenAction", "/AA", "/Launch", "/EmbeddedFile" })
            if (text.Contains(marker))
                return Fail("PDF with active/script content is not allowed. Upload a plain PDF or a picture.");
        byte[] stored = bytes.Take(eof + 5).ToArray();
        return new Result(true, "", stored, ".pdf", "application/pdf", null, Sha256Hex(stored));
    }

    private static Result ProcessWebp(byte[] bytes)
    {
        // RIFF size field (little-endian at offset 4) = file size - 8.
        long declared = BitConverter.ToUInt32(bytes, 4) + 8L;
        if (declared < 20 || declared > bytes.Length)
            return Fail("WebP file is damaged.");
        byte[] stored = bytes.Take((int)declared).ToArray(); // drop trailing payload
        return new Result(true, "", stored, ".webp", "image/webp", stored, Sha256Hex(stored));
    }

    private static byte[] FlattenToRgb(byte[] rgba, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (int i = 0, j = 0; i < rgba.Length; i += 4, j += 3)
        {
            int a = rgba[i + 3];
            rgb[j] = (byte)((rgba[i] * a + 255 * (255 - a)) / 255);
            rgb[j + 1] = (byte)((rgba[i + 1] * a + 255 * (255 - a)) / 255);
            rgb[j + 2] = (byte)((rgba[i + 2] * a + 255 * (255 - a)) / 255);
        }
        return rgb;
    }

    // Bilinear resize: smooth enough for list cards, no external library.
    private static byte[] ResizeRgb(byte[] src, int sw, int sh, int dw, int dh)
    {
        var dst = new byte[dw * dh * 3];
        for (int y = 0; y < dh; y++)
        {
            double sy = (y + 0.5) * sh / dh - 0.5;
            int y0 = Math.Max(0, (int)Math.Floor(sy));
            int y1 = Math.Min(sh - 1, y0 + 1);
            double fy = Math.Clamp(sy - y0, 0, 1);
            for (int x = 0; x < dw; x++)
            {
                double sx = (x + 0.5) * sw / dw - 0.5;
                int x0 = Math.Max(0, (int)Math.Floor(sx));
                int x1 = Math.Min(sw - 1, x0 + 1);
                double fx = Math.Clamp(sx - x0, 0, 1);
                int d = (y * dw + x) * 3;
                for (int ch = 0; ch < 3; ch++)
                {
                    double top = src[(y0 * sw + x0) * 3 + ch] * (1 - fx) +
                                 src[(y0 * sw + x1) * 3 + ch] * fx;
                    double bottom = src[(y1 * sw + x0) * 3 + ch] * (1 - fx) +
                                    src[(y1 * sw + x1) * 3 + ch] * fx;
                    dst[d + ch] = (byte)Math.Round(top * (1 - fy) + bottom * fy);
                }
            }
        }
        return dst;
    }

    private static byte[] EncodeJpeg(byte[] rgb, int width, int height, int quality)
    {
        using var stream = new MemoryStream();
        new ImageWriter().WriteJpg(rgb, width, height,
            StbImageWriteSharp.ColorComponents.RedGreenBlue, stream, quality);
        return stream.ToArray();
    }
}
