public class GalleryService(GalleryRepository photos)
{
    const int MaxBytes = 5 * 1024 * 1024;
    const string SizeError = "Ảnh phải có dung lượng từ 1 byte đến 5 MB.";

    public Task<GalleryPageDto> ListAsync(int page, CancellationToken ct) => photos.ListAsync(page, ct);

    public Task<GalleryPhoto?> FindAsync(int id, CancellationToken ct) => photos.FindAsync(id, ct);

    public Task<bool> DeleteAsync(int id, CancellationToken ct) => photos.DeleteAsync(id, ct);

    public async Task<Result<GalleryPhotoDto>> UploadAsync(string name, Stream stream, long? length, CancellationToken ct)
    {
        name = Path.GetFileName(name.Replace('\\', '/')).Trim();
        if (name.Length is 0 or > 255)
            return Result<GalleryPhotoDto>.Fail("Tên tệp ảnh phải từ 1 đến 255 ký tự.", ErrorKind.Invalid);
        if (length is 0 or > MaxBytes)
            return Result<GalleryPhotoDto>.Fail(SizeError, ErrorKind.Invalid);

        var content = new byte[length is > 0 ? (int)length.Value : MaxBytes + 1];
        var read = await stream.ReadAtLeastAsync(content, content.Length, throwOnEndOfStream: false, cancellationToken: ct);
        if (read is 0 or > MaxBytes)
            return Result<GalleryPhotoDto>.Fail(SizeError, ErrorKind.Invalid);
        if (read != content.Length)
            Array.Resize(ref content, read);

        var contentType = DetectContentType(content);
        if (contentType is null)
            return Result<GalleryPhotoDto>.Fail("Chỉ hỗ trợ ảnh JPEG, PNG và WebP.", ErrorKind.Invalid);

        var photo = new GalleryPhoto { Name = name, ContentType = contentType, Content = content };
        await photos.AddAsync(photo, ct);
        return Result<GalleryPhotoDto>.Ok(new(photo.Id, photo.Name, photo.CreatedUtc));
    }

    private static string? DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            return "image/jpeg";
        if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return "image/png";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8))
            return "image/webp";
        return null;
    }
}
