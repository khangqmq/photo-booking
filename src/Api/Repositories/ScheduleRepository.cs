using Microsoft.EntityFrameworkCore;

public class ScheduleRepository(AppDbContext db)
{
    public Task<List<WorkingHour>> ListWorkingHoursAsync(CancellationToken ct, DayOfWeek? day = null)
    {
        var query = db.WorkingHours.AsNoTracking();
        return day is { } value
            ? query.Where(w => w.Day == value).ToListAsync(ct)
            : query.OrderBy(w => w.Day).ThenBy(w => w.Start).ToListAsync(ct);
    }

    public async Task ReplaceWorkingHoursAsync(List<WorkingHour> hours, CancellationToken ct)
    {
        db.WorkingHours.RemoveRange(await db.WorkingHours.ToListAsync(ct));
        db.WorkingHours.AddRange(hours);
        await db.SaveChangesAsync(ct);
    }

    public Task<List<TimeOff>> ListTimeOffAsync(DateTime now, CancellationToken ct) =>
        db.TimeOffs.AsNoTracking().Where(t => t.EndUtc > now).OrderBy(t => t.StartUtc).ToListAsync(ct);

    public async Task AddTimeOffAsync(TimeOff timeOff, CancellationToken ct)
    {
        db.TimeOffs.Add(timeOff);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteTimeOffAsync(int id, CancellationToken ct)
    {
        var timeOff = await db.TimeOffs.FindAsync([id], ct);
        if (timeOff is null) return false;

        db.TimeOffs.Remove(timeOff);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<(DateTime StartUtc, DateTime EndUtc)>> ListBlockedPeriodsAsync(
        DateTime start, DateTime end, CancellationToken ct)
    {
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.Status != BookingStatus.Cancelled && b.StartUtc < end && b.EndUtc > start)
            .Select(b => new { b.StartUtc, b.EndUtc }).ToListAsync(ct);
        var timeOff = await db.TimeOffs.AsNoTracking()
            .Where(t => t.StartUtc < end && t.EndUtc > start)
            .Select(t => new { t.StartUtc, t.EndUtc }).ToListAsync(ct);

        return bookings.Concat(timeOff).Select(p => (p.StartUtc, p.EndUtc)).ToList();
    }
}
