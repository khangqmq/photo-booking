using System.Net;
using Microsoft.EntityFrameworkCore;

public record AdminServiceDto(int Id, string Name, string Description,
    int DurationMinutes, decimal Price, bool IsActive);
public record AdminServiceRequest(string Name, string? Description,
    int DurationMinutes, decimal Price, bool IsActive);
public record AdminBookingDto(Guid Id, string ServiceName, DateTime StartUtc, DateTime EndUtc,
    string Status, string CustomerName, string CustomerEmail, string CustomerPhone,
    string? Note, string Version);
public record BookingActionRequest(string Version, string? Reason);
public record WorkingHourDto(int Day, string Start, string End);   // Day: 0 = Chủ nhật
public record TimeOffRequest(DateOnly FromDate, DateOnly ToDate, string? Reason);
public record TimeOffDto(int Id, DateOnly FromDate, DateOnly ToDate, string Reason);
public record TimeOffResult(TimeOffDto TimeOff, List<AdminBookingDto> Conflicts);

public static class AdminEndpoints
{
    static readonly TimeZoneInfo Vn = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization("Admin");
        MapServices(admin);
        MapBookings(admin);
        MapWorkingHours(admin);
        MapTimeOff(admin);
    }

    // ---------------------------------------------------------------- Gói chụp
    static void MapServices(RouteGroupBuilder g)
    {
        g.MapGet("/services", async (AppDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Services.AsNoTracking().OrderBy(s => s.Id)
                .Select(s => new AdminServiceDto(s.Id, s.Name, s.Description,
                    s.DurationMinutes, s.Price, s.IsActive))
                .ToListAsync(ct)));

        g.MapPost("/services", async (AdminServiceRequest r, AppDbContext db, CancellationToken ct) =>
        {
            if (ValidateService(r) is { } errors) return Results.ValidationProblem(errors);
            var s = new Service { Name = r.Name.Trim() };
            ApplyService(s, r);
            db.Services.Add(s);
            await db.SaveChangesAsync(ct);
            return Results.Created("/api/admin/services/" + s.Id, ToServiceDto(s));
        });

        g.MapPut("/services/{id:int}", async (int id, AdminServiceRequest r,
            AppDbContext db, CancellationToken ct) =>
        {
            if (ValidateService(r) is { } errors) return Results.ValidationProblem(errors);
            var s = await db.Services.FindAsync([id], ct);
            if (s is null) return Results.NotFound();
            ApplyService(s, r);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToServiceDto(s));
        });
    }

    static Dictionary<string, string[]>? ValidateService(AdminServiceRequest r)
    {
        var e = new Dictionary<string, string[]>();
        var step = AvailabilityService.StepMinutes;
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Trim().Length > 100)
            e["name"] = ["Tên gói bắt buộc, tối đa 100 ký tự."];
        if (r.Description is { Length: > 500 })
            e["description"] = ["Mô tả tối đa 500 ký tự."];
        if (r.DurationMinutes < step || r.DurationMinutes > 480 || r.DurationMinutes % step != 0)
            e["durationMinutes"] = [$"Thời lượng phải là bội số của {step} phút, tối đa 480 phút."];
        if (r.Price < 0)
            e["price"] = ["Giá không được âm."];
        return e.Count > 0 ? e : null;
    }

    static void ApplyService(Service s, AdminServiceRequest r)
    {
        s.Name = r.Name.Trim();
        s.Description = r.Description?.Trim() ?? "";
        s.DurationMinutes = r.DurationMinutes;
        s.Price = r.Price;
        s.IsActive = r.IsActive;
    }

    static AdminServiceDto ToServiceDto(Service s) =>
        new(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive);

    // ------------------------------------------------------------------- Đơn
    static void MapBookings(RouteGroupBuilder g)
    {
        g.MapGet("/bookings", async (DateOnly from, DateOnly to, string? status,
            AppDbContext db, CancellationToken ct) =>
        {
            if (to < from || to.DayNumber - from.DayNumber > 92)
                return Results.Problem("Khoảng ngày không hợp lệ (tối đa 92 ngày).", statusCode: 400);

            var fromUtc = AvailabilityService.ToUtc(from, TimeSpan.Zero);
            var toUtc = AvailabilityService.ToUtc(to.AddDays(1), TimeSpan.Zero);

            var q = db.Bookings.AsNoTracking().Include(b => b.Service)
                .Where(b => b.StartUtc >= fromUtc && b.StartUtc < toUtc);
            if (Enum.TryParse<BookingStatus>(status, out var st))
                q = q.Where(b => b.Status == st);

            var list = await q.OrderBy(b => b.StartUtc).ToListAsync(ct);
            return Results.Ok(list.Select(b => ToBookingDto(b)).ToList());
        });

        g.MapPost("/bookings/{id:guid}/confirm", async (Guid id, BookingActionRequest r,
            AppDbContext db, CancellationToken ct) =>
        {
            var b = await db.Bookings.Include(x => x.Service)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (b is null) return Results.NotFound();
            if (!TrySetVersion(db, b, r.Version))
                return Results.Problem("Phiên bản dữ liệu không hợp lệ.", statusCode: 400);
            if (b.Status != BookingStatus.Pending)
                return Results.Problem("Chỉ xác nhận được đơn đang chờ xác nhận.", statusCode: 409);

            b.Status = BookingStatus.Confirmed;
            QueueEmail(db, b, "Lịch chụp hình của bạn đã được xác nhận",
                "Studio đã xác nhận lịch chụp của bạn. Hẹn gặp bạn đúng giờ nhé.");
            return await SaveAsync(db, b, ct);
        });

        g.MapPost("/bookings/{id:guid}/cancel", async (Guid id, BookingActionRequest r,
            AppDbContext db, CancellationToken ct) =>
        {
            var b = await db.Bookings.Include(x => x.Service).Include(x => x.Slots)
                .FirstOrDefaultAsync(x => x.Id == id, ct);
            if (b is null) return Results.NotFound();
            if (!TrySetVersion(db, b, r.Version))
                return Results.Problem("Phiên bản dữ liệu không hợp lệ.", statusCode: 400);
            if (b.Status is BookingStatus.Cancelled or BookingStatus.Completed)
                return Results.Problem("Đơn này không thể hủy.", statusCode: 409);

            b.Status = BookingStatus.Cancelled;
            db.BookingSlots.RemoveRange(b.Slots);   // nhả các ô giờ đã giữ

            var reason = (r.Reason ?? "").Trim();
            if (reason.Length > 200) reason = reason[..200];
            QueueEmail(db, b, "Lịch chụp hình đã bị hủy",
                "Rất tiếc, lịch chụp của bạn đã bị hủy." + (reason == "" ? "" : " Lý do: " + reason));
            return await SaveAsync(db, b, ct);
        });
    }

    // Dùng rowversion đã đọc ở giao diện làm giá trị gốc để phát hiện sửa đồng thời
    static bool TrySetVersion(AppDbContext db, Booking b, string? version)
    {
        if (string.IsNullOrEmpty(version)) return false;
        try
        {
            db.Entry(b).Property(x => x.Version).OriginalValue = Convert.FromBase64String(version);
            return true;
        }
        catch (FormatException) { return false; }
    }

    static async Task<IResult> SaveAsync(AppDbContext db, Booking b, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToBookingDto(b));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                "Đơn vừa được thay đổi bởi người khác. Danh sách sẽ được tải lại.",
                statusCode: 409);
        }
    }

    static void QueueEmail(AppDbContext db, Booking b, string subject, string message)
    {
        var when = TimeZoneInfo.ConvertTimeFromUtc(b.StartUtc, Vn).ToString("dd/MM/yyyy HH:mm");
        var body =
            $"<p>Xin chào {WebUtility.HtmlEncode(b.CustomerName)},</p>" +
            $"<p>{WebUtility.HtmlEncode(message)}</p>" +
            $"<p><strong>{WebUtility.HtmlEncode(b.Service.Name)}</strong><br/>Thời gian: {when}</p>";
        db.EmailOutbox.Add(new EmailOutbox { To = b.CustomerEmail, Subject = subject, Body = body });
    }

    static AdminBookingDto ToBookingDto(Booking b) =>
        new(b.Id, b.Service.Name, b.StartUtc, b.EndUtc, b.Status.ToString(),
            b.CustomerName, b.CustomerEmail, b.CustomerPhone, b.Note,
            Convert.ToBase64String(b.Version));

    // ---------------------------------------------------------- Giờ làm việc
    static void MapWorkingHours(RouteGroupBuilder g)
    {
        g.MapGet("/working-hours", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.WorkingHours.AsNoTracking()
                .OrderBy(w => w.Day).ThenBy(w => w.Start).ToListAsync(ct);
            return Results.Ok(list.Select(w =>
                new WorkingHourDto((int)w.Day, w.Start.ToString("HH:mm"), w.End.ToString("HH:mm"))));
        });

        // Thay toàn bộ giờ làm việc; mỗi ngày tối đa một khoảng giờ
        g.MapPut("/working-hours", async (List<WorkingHourDto> rows,
            AppDbContext db, CancellationToken ct) =>
        {
            var parsed = new List<WorkingHour>();
            foreach (var r in rows)
            {
                if (r.Day is < 0 or > 6
                    || !TimeOnly.TryParseExact(r.Start, "HH:mm", out var s)
                    || !TimeOnly.TryParseExact(r.End, "HH:mm", out var e)
                    || s >= e)
                    return Results.Problem(
                        "Giờ làm việc không hợp lệ: giờ mở phải sớm hơn giờ đóng (định dạng HH:mm).",
                        statusCode: 400);
                parsed.Add(new WorkingHour { Day = (DayOfWeek)r.Day, Start = s, End = e });
            }
            if (parsed.GroupBy(p => p.Day).Any(x => x.Count() > 1))
                return Results.Problem("Mỗi ngày chỉ được một khoảng giờ.", statusCode: 400);

            db.WorkingHours.RemoveRange(await db.WorkingHours.ToListAsync(ct));
            db.WorkingHours.AddRange(parsed);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    // -------------------------------------------------------------- Ngày nghỉ
    static void MapTimeOff(RouteGroupBuilder g)
    {
        g.MapGet("/time-off", async (AppDbContext db, CancellationToken ct) =>
        {
            var now = DateTime.UtcNow;
            var list = await db.TimeOffs.AsNoTracking()
                .Where(t => t.EndUtc > now).OrderBy(t => t.StartUtc).ToListAsync(ct);
            return Results.Ok(list.Select(t => ToTimeOffDto(t)).ToList());
        });

        // Không tự hủy đơn trùng: chỉ trả về danh sách để admin xử lý
        g.MapPost("/time-off", async (TimeOffRequest r, AppDbContext db, CancellationToken ct) =>
        {
            if (r.ToDate < r.FromDate)
                return Results.Problem("Ngày kết thúc phải từ ngày bắt đầu trở đi.", statusCode: 400);

            var startUtc = AvailabilityService.ToUtc(r.FromDate, TimeSpan.Zero);
            var endUtc = AvailabilityService.ToUtc(r.ToDate.AddDays(1), TimeSpan.Zero);

            var t = new TimeOff { StartUtc = startUtc, EndUtc = endUtc, Reason = (r.Reason ?? "").Trim() };
            db.TimeOffs.Add(t);
            await db.SaveChangesAsync(ct);

            var conflicts = await db.Bookings.AsNoTracking().Include(b => b.Service)
                .Where(b => b.Status != BookingStatus.Cancelled
                         && b.StartUtc < endUtc && b.EndUtc > startUtc)
                .OrderBy(b => b.StartUtc).ToListAsync(ct);

            return Results.Ok(new TimeOffResult(
                ToTimeOffDto(t), conflicts.Select(b => ToBookingDto(b)).ToList()));
        });

        g.MapDelete("/time-off/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var t = await db.TimeOffs.FindAsync([id], ct);
            if (t is null) return Results.NotFound();
            db.TimeOffs.Remove(t);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    static TimeOffDto ToTimeOffDto(TimeOff t) => new(t.Id,
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(t.StartUtc, Vn)),
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(t.EndUtc.AddMinutes(-1), Vn)),
        t.Reason);
}