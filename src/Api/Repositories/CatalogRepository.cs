using Microsoft.EntityFrameworkCore;

public class CatalogRepository(AppDbContext db)
{
    public Task<BookingFeeSettings> GetBookingFeesAsync(CancellationToken ct) =>
        db.BookingFees.SingleAsync(ct);

    public Task<List<ServiceDto>> ListActiveAsync(CancellationToken ct) =>
        db.Services.AsNoTracking().Where(s => s.IsActive)
            .Select(s => new ServiceDto(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price))
            .ToListAsync(ct);

    public Task<List<AdminServiceDto>> ListAllAsync(CancellationToken ct) =>
        db.Services.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new AdminServiceDto(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive))
            .ToListAsync(ct);

    public Task<Service?> FindActiveAsync(int id, CancellationToken ct) =>
        db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id && s.IsActive, ct);

    public ValueTask<Service?> FindAsync(int id, CancellationToken ct) =>
        db.Services.FindAsync([id], ct);

    public async Task AddAsync(Service service, CancellationToken ct)
    {
        db.Services.Add(service);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
