public class GalleryPhoto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string ContentType { get; set; }
    public required byte[] Content { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
