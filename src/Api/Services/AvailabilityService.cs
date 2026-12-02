public class AvailabilityService(CatalogRepository catalog, ScheduleRepository schedule, TimeProvider clock)
{
    public const int StepMinutes = 30;
    const int MinLeadHours = 2;

    public async Task<List<DateTime>> GetSlotsAsync(
        DateOnly date, int serviceId, CancellationToken ct)
    {
        var service = await catalog.FindActiveAsync(serviceId, ct);
        if (service is null) return [];

        var hours = await schedule.ListWorkingHoursAsync(ct, date.DayOfWeek);
        var dayStart = VietnamTime.ToUtc(date, TimeSpan.Zero);
        var blocked = await schedule.ListBlockedPeriodsAsync(dayStart, dayStart.AddDays(1), ct);

        var duration = TimeSpan.FromMinutes(service.DurationMinutes);
        var earliest = clock.GetUtcNow().UtcDateTime.AddHours(MinLeadHours);
        var result = new List<DateTime>();

        foreach (var h in hours)
        {
            for (var t = h.Start.ToTimeSpan();
                 t + duration <= h.End.ToTimeSpan();
                 t += TimeSpan.FromMinutes(StepMinutes))
            {
                var start = VietnamTime.ToUtc(date, t);
                var end = start + duration;
                if (start < earliest) continue;
                if (blocked.Any(x => start < x.EndUtc && end > x.StartUtc)) continue;
                result.Add(start);
            }
        }
        return result;
    }
}
