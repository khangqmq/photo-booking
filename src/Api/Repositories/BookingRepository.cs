using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

public class BookingRepository(AppDbContext db)
{
    public Task<bool> HasLoyaltyDiscountAvailableAsync(string customerId, CancellationToken ct) =>
        db.Bookings.Where(b => b.CustomerId == customerId && b.Status != BookingStatus.Cancelled)
            .GroupBy(b => b.CustomerId)
            .Select(bookings => bookings.Count() >= 3 && bookings.Count(b => b.LoyaltyDiscount != null) == 0)
            .FirstOrDefaultAsync(ct);

    public async Task<IDbContextTransaction> BeginCustomerBookingAsync(string customerId, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            // Serialize quotes at checkout for the same customer across API instances.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT 1 FROM photobooking."AspNetUsers" WHERE "Id" = {customerId} FOR NO KEY UPDATE""", ct);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<List<Booking>> ListForCustomerAsync(string customerId, CancellationToken ct) =>
        db.Bookings.AsNoTracking().Include(b => b.Service)
            .Where(b => b.CustomerId == customerId)
            .OrderByDescending(b => b.StartUtc).ThenByDescending(b => b.CreatedUtc)
            .ToListAsync(ct);

    public Task<Booking?> FindForCustomerAsync(string customerId, Guid bookingId, CancellationToken ct) =>
        db.Bookings.AsNoTracking().Include(b => b.Service)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct);

    public async Task<(string? Name, string? Phone)> FindLatestCustomerContactAsync(string customerId, CancellationToken ct)
    {
        var latest = await db.Bookings.AsNoTracking()
            .Where(b => b.CustomerId == customerId)
            .OrderByDescending(b => b.CreatedUtc)
            .Select(b => new { b.CustomerName, b.CustomerPhone })
            .FirstOrDefaultAsync(ct);
        return (latest?.CustomerName, latest?.CustomerPhone);
    }

    public Task<Booking?> FindManageableAsync(string token, CancellationToken ct) =>
        db.Bookings.AsNoTracking().Include(b => b.Service)
            .FirstOrDefaultAsync(b => b.ManageToken == token.ToUpperInvariant(), ct);

    public Task<Booking?> FindForCancellationAsync(string token, CancellationToken ct) =>
        db.Bookings.Include(b => b.Slots)
            .FirstOrDefaultAsync(b => b.ManageToken == token.ToUpperInvariant(), ct);

    public Task<Booking?> FindForAdminAsync(Guid id, bool includeSlots, CancellationToken ct)
    {
        IQueryable<Booking> query = db.Bookings.Include(b => b.Service);
        if (includeSlots) query = query.Include(b => b.Slots);
        return query.FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    public Task<List<Booking>> ListAsync(DateTime from, DateTime to, BookingStatus? status,
        int page, int size, CancellationToken ct)
    {
        var query = db.Bookings.AsNoTracking().Include(b => b.Service)
            .Where(b => b.StartUtc >= from && b.StartUtc < to);
        if (status is { } value) query = query.Where(b => b.Status == value);

        return query.OrderBy(b => b.StartUtc).ThenBy(b => b.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
    }

    public Task<List<Booking>> ListConflictsAsync(DateTime start, DateTime end, CancellationToken ct) =>
        db.Bookings.AsNoTracking().Include(b => b.Service)
            .Where(b => b.Status != BookingStatus.Cancelled && b.StartUtc < end && b.EndUtc > start)
            .OrderBy(b => b.StartUtc).ToListAsync(ct);

    public Task<List<RevenueDayDto>> ListRevenueAsync(DateTime from, DateTime to, CancellationToken ct) =>
        db.Bookings.Where(b => b.Status == BookingStatus.Completed && b.StartUtc >= from && b.StartUtc < to)
            .GroupBy(b => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(b.StartUtc, VietnamTime.ZoneId)))
            .OrderBy(group => group.Key)
            .Select(group => new RevenueDayDto(group.Key, group.Sum(b => b.RecognizedRevenue ?? 0m),
                group.Count(), group.Count(b => b.RecognizedRevenue == null)))
            .ToListAsync(ct);

    public async Task<bool> TryCreateAsync(Booking booking, EmailOutbox email, CancellationToken ct)
    {
        db.Bookings.Add(booking);
        db.EmailOutbox.Add(email);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.DeadlockDetected })
        {
            return false;
        }
    }

    public async Task<bool> TrySaveChangeAsync(Booking booking, uint version, EmailOutbox? email,
        CancellationToken ct)
    {
        db.Entry(booking).Property(b => b.Version).OriginalValue = version;
        if (booking.Status == BookingStatus.Cancelled) db.BookingSlots.RemoveRange(booking.Slots);
        if (email is not null) db.EmailOutbox.Add(email);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
