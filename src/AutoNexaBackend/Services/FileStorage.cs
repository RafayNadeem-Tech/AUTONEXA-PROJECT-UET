namespace AutoNexaBackend.Services;

// FileStorage: safe upload handling for payment proofs, dealer documents
// and car pictures. Rules:
// - Check REAL file bytes, then decode + re-encode pictures
//   (ImageProcessor) so polyglot payloads/metadata cannot survive.
// - Random stored name, fixed folder outside the web root, size limit.
// - Car pictures also get a max-800px thumbnail file for list cards.
// - Download only through an authorized endpoint that checks owner/Admin.
public static class FileStorage
{
    public const int MaxBytes = 5 * 1024 * 1024; // 5 MB per file

    public static string UploadRoot =>
        Environment.GetEnvironmentVariable("AUTONEXA_UPLOAD_DIR")
        ?? Path.Combine(Directory.GetCurrentDirectory(), "uploads");

    public record SavedFile(bool Ok, string Message, string StoredName,
        string ContentType, int Size, string Sha256, string ThumbStoredName);

    private static SavedFile Fail(string message)
        => new(false, message, null, null, 0, null, null);

    private static SavedFile SaveBytes(byte[] bytes, string subFolder,
        bool allowPdf, bool makeThumb)
    {
        if (bytes == null || bytes.Length == 0) return Fail("File is empty.");
        if (bytes.Length > MaxBytes) return Fail("File is too large. Maximum 5 MB.");
        var processed = ImageProcessor.Process(bytes, allowPdf, makeThumb);
        if (!processed.Ok) return Fail(processed.Message);
        string folder = Path.Combine(UploadRoot, subFolder);
        Directory.CreateDirectory(folder);
        string baseName = Guid.NewGuid().ToString("N");
        string storedName = baseName + processed.Ext;
        File.WriteAllBytes(Path.Combine(folder, storedName), processed.Bytes);
        string thumbName = null;
        if (makeThumb && processed.ThumbBytes != null)
        {
            thumbName = baseName + "_thumb.jpg";
            File.WriteAllBytes(Path.Combine(folder, thumbName), processed.ThumbBytes);
        }
        return new SavedFile(true, "", subFolder + "/" + storedName,
            processed.ContentType, processed.Bytes.Length, processed.Sha256,
            thumbName == null ? null : subFolder + "/" + thumbName);
    }

    public static async Task<SavedFile> SaveFormFile(IFormFile file,
        string subFolder, bool allowPdf, bool makeThumb = false)
    {
        if (file == null || file.Length == 0) return Fail("File is empty.");
        if (file.Length > MaxBytes) return Fail("File is too large. Maximum 5 MB.");
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        return SaveBytes(ms.ToArray(), subFolder, allowPdf, makeThumb);
    }

    public static SavedFile SaveBase64(string base64, string subFolder, bool allowPdf)
    {
        // Reject oversized text before allocating the decoded bytes.
        if (base64 != null && base64.Length > (MaxBytes * 4 / 3 + 1024))
            return Fail("File is too large. Maximum 5 MB.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(base64 ?? ""); }
        catch { return Fail("File data is not valid."); }
        return SaveBytes(bytes, subFolder, allowPdf, makeThumb: false);
    }

    // Thumbnail path for a stored car picture, when one was generated.
    public static string ThumbPathFor(string storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName)) return null;
        string noExt = storedName.Substring(0,
            storedName.Length - Path.GetExtension(storedName).Length);
        string thumb = ResolvePath(noExt + "_thumb.jpg");
        return thumb != null && File.Exists(thumb) ? thumb : null;
    }

    // Resolve a stored name safely: no "..", must stay inside UploadRoot.
    public static string ResolvePath(string storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName)) return null;
        string root = Path.GetFullPath(UploadRoot);
        string full = Path.GetFullPath(Path.Combine(root, storedName));
        return full.StartsWith(root + Path.DirectorySeparatorChar) ? full : null;
    }

    public static void DeleteStored(string storedName)
    {
        try
        {
            string path = ResolvePath(storedName);
            if (path != null && File.Exists(path)) File.Delete(path);
            string thumb = ThumbPathFor(storedName);
            if (thumb != null) File.Delete(thumb);
        }
        catch { /* orphan cleanup is host job; DB row is already gone */ }
    }
}
