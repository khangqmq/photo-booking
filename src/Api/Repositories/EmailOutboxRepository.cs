using Microsoft.EntityFrameworkCore;

public class EmailOutboxRepository(AppDbContext db)
{
    public Task<List<EmailOutbox>> ListPendingAsync(CancellationToken ct) =>
        db.EmailOutbox.Where(e => e.SentUtc == null && e.Attempts < 5)
            .OrderBy(e => e.Id).Take(20).ToListAsync(ct);

    public Task<List<Booking>> ListRemindersDueAsync(DateTime from, DateTime to, CancellationToken ct) =>
        db.Bookings.Include(b => b.Service)
            .Where(b => b.Status == BookingStatus.Confirmed && b.ReminderSentUtc == null
                && b.StartUtc >= from && b.StartUtc <= to)
            .ToListAsync(ct);

    public void Enqueue(EmailOutbox email) => db.EmailOutbox.Add(email);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
