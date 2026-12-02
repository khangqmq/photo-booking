public record GalleryPhotoDto(int Id, string Name, DateTime CreatedUtc);
public record GalleryPageDto(IReadOnlyList<GalleryPhotoDto> Photos, bool HasMore);
