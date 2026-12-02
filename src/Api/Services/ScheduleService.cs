public class ScheduleService(ScheduleRepository schedule, BookingRepository bookings)
{
    public async Task<List<WorkingHourDto>> ListWorkingHoursAsync(CancellationToken ct)
    {
        var hours = await schedule.ListWorkingHoursAsync(ct);
        return hours.Select(w => new WorkingHourDto((int)w.Day, w.Start.ToString("HH:mm"), w.End.ToString("HH:mm")))
            .ToList();
    }

    public async Task<Result<bool>> ReplaceWorkingHoursAsync(List<WorkingHourDto> rows, CancellationToken ct)
    {
        var parsed = new List<WorkingHour>();
        foreach (var row in rows)
        {
            if (row.Day is < 0 or > 6 ||
                !TimeOnly.TryParseExact(row.Start, "HH:mm", out var start) ||
                !TimeOnly.TryParseExact(row.End, "HH:mm", out var end) ||
                start >= end)
            {
                return Result<bool>.Fail(
                    "Giờ làm việc không hợp lệ: giờ mở phải sớm hơn giờ đóng (định dạng HH:mm).", ErrorKind.Invalid);
            }

            parsed.Add(new WorkingHour { Day = (DayOfWeek)row.Day, Start = start, End = end });
        }

        if (parsed.GroupBy(w => w.Day).Any(group => group.Count() > 1))
            return Result<bool>.Fail("Mỗi ngày chỉ được một khoảng giờ.", ErrorKind.Invalid);

        await schedule.ReplaceWorkingHoursAsync(parsed, ct);
        return Result<bool>.Ok(true);
    }

    public async Task<List<TimeOffDto>> ListTimeOffAsync(CancellationToken ct)
    {
        var timeOff = await schedule.ListTimeOffAsync(DateTime.UtcNow, ct);
        return timeOff.Select(ToDto).ToList();
    }

    public async Task<Result<TimeOffResult>> AddTimeOffAsync(TimeOffRequest request, CancellationToken ct)
    {
        if (request.ToDate < request.FromDate)
            return Result<TimeOffResult>.Fail("Ngày kết thúc phải từ ngày bắt đầu trở đi.", ErrorKind.Invalid);

        var timeOff = new TimeOff
        {
            StartUtc = VietnamTime.ToUtc(request.FromDate, TimeSpan.Zero),
            EndUtc = VietnamTime.ToUtc(request.ToDate.AddDays(1), TimeSpan.Zero),
            Reason = (request.Reason ?? "").Trim()
        };

        await schedule.AddTimeOffAsync(timeOff, ct);
        var conflicts = await bookings.ListConflictsAsync(timeOff.StartUtc, timeOff.EndUtc, ct);
        return Result<TimeOffResult>.Ok(new(ToDto(timeOff), conflicts.Select(AdminBookingDto.From).ToList()));
    }

    public Task<bool> DeleteTimeOffAsync(int id, CancellationToken ct) => schedule.DeleteTimeOffAsync(id, ct);

    static TimeOffDto ToDto(TimeOff timeOff) =>
        new(timeOff.Id,
            DateOnly.FromDateTime(VietnamTime.FromUtc(timeOff.StartUtc)),
            DateOnly.FromDateTime(VietnamTime.FromUtc(timeOff.EndUtc.AddMinutes(-1))),
            timeOff.Reason);
}
