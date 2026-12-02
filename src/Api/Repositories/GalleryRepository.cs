using Microsoft.EntityFrameworkCore;

public class GalleryRepository(AppDbContext db)
{
    public async Task<GalleryPageDto> ListAsync(int page, CancellationToken ct)
    {
        const int pageSize = 24;
        var skip = (Math.Clamp(page, 1, int.MaxValue / pageSize) - 1) * pageSize;
        var photos = await db.GalleryPhotos.OrderByDescending(photo => photo.Id)
            .Skip(skip).Take(pageSize + 1)
            .Select(photo => new GalleryPhotoDto(photo.Id, photo.Name, photo.CreatedUtc))
            .ToListAsync(ct);
        return new(photos.Take(pageSize).ToList(), photos.Count > pageSize);
    }

    public Task<GalleryPhoto?> FindAsync(int id, CancellationToken ct) =>
        db.GalleryPhotos.AsNoTracking().SingleOrDefaultAsync(photo => photo.Id == id, ct);

    public async Task AddAsync(GalleryPhoto photo, CancellationToken ct)
    {
        db.GalleryPhotos.Add(photo);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct) =>
        await db.GalleryPhotos.Where(photo => photo.Id == id).ExecuteDeleteAsync(ct) != 0;
}
