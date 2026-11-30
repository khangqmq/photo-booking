
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

// ==================== DTO ====================

public record AdminServiceDto(
    int Id,
    string Name,
    string Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);

public record AdminServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price,
    bool IsActive);

public record AdminBookingDto(
    Guid Id,
    string ServiceName,
    DateTime StartUtc,
    DateTime EndUtc,
    string Status,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    string? Note,
    string Version);

public record BookingActionRequest(
    string Version,
    string? Reason);

public record WorkingHourDto(
    int Day,
    string Start,
    string End);

public record TimeOffRequest(
    DateOnly FromDate,
    DateOnly ToDate,
    string? Reason);

public record TimeOffDto(
    int Id,
    DateOnly FromDate,
    DateOnly ToDate,
    string Reason);

public record TimeOffResult(
    TimeOffDto TimeOff,
    List<AdminBookingDto> Conflicts);

// ==================== ADMIN ENDPOINTS ====================

public static class AdminEndpoints
{
    static readonly TimeZoneInfo Vn =
        TimeZoneInfo.FindSystemTimeZoneById(
            "Asia/Ho_Chi_Minh");

    public static void MapAdminEndpoints(
        this WebApplication app)
    {
        var admin = app
            .MapGroup("/api/admin")
            .RequireAuthorization("Admin")
            .AddEndpointFilter<CsrfFilter>();

        MapServices(admin);
        MapBookings(admin);
        MapWorkingHours(admin);
        MapTimeOff(admin);
    }

    // ==================== SERVICES ====================

    static void MapServices(RouteGroupBuilder g)
    {
        // GET: Danh sách gói chụp.
        g.MapGet("/services",
            async (
                AppDbContext db,
                CancellationToken ct) =>
            {
                var services = await db.Services
                    .AsNoTracking()
                    .OrderBy(s => s.Id)
                    .Select(s => new AdminServiceDto(
                        s.Id,
                        s.Name,
                        s.Description,
                        s.DurationMinutes,
                        s.Price,
                        s.IsActive))
                    .ToListAsync(ct);

                return Results.Ok(services);
            });

        // POST: Tạo gói chụp.
        g.MapPost("/services",
            async (
                AdminServiceRequest request,
                AppDbContext db,
                HybridCache cache,
                CancellationToken ct) =>
            {
                if (ValidateService(request) is { } errors)
                {
                    return Results.ValidationProblem(errors);
                }

                var service = new Service
                {
                    Name = request.Name.Trim()
                };

                ApplyService(service, request);

                db.Services.Add(service);

                await db.SaveChangesAsync(ct);

                // Xóa cache khi tạo gói mới.
                await cache.RemoveAsync(
                    "services:active",
                    ct);

                return Results.Created(
                    "/api/admin/services/" + service.Id,
                    ToServiceDto(service));
            });

        // PUT: Cập nhật gói chụp.
        g.MapPut("/services/{id:int}",
            async (
                int id,
                AdminServiceRequest request,
                AppDbContext db,
                HybridCache cache,
                CancellationToken ct) =>
            {
                if (ValidateService(request) is { } errors)
                {
                    return Results.ValidationProblem(errors);
                }

                var service = await db.Services.FindAsync(
                    [id],
                    ct);

                if (service is null)
                {
                    return Results.NotFound();
                }

                ApplyService(service, request);

                await db.SaveChangesAsync(ct);

                // Xóa cache khi cập nhật gói.
                await cache.RemoveAsync(
                    "services:active",
                    ct);

                return Results.Ok(ToServiceDto(service));
            });
    }

    // ==================== VALIDATE SERVICE ====================

    static Dictionary<string, string[]>? ValidateService(
        AdminServiceRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var step = AvailabilityService.StepMinutes;

        if (string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Trim().Length > 100)
        {
            errors["name"] =
                ["Tên gói bắt buộc, tối đa 100 ký tự."];
        }

        if (request.Description is { Length: > 500 })
        {
            errors["description"] =
                ["Mô tả tối đa 500 ký tự."];
        }

        if (
            request.DurationMinutes < step ||
            request.DurationMinutes > 480 ||
            request.DurationMinutes % step != 0)
        {
            errors["durationMinutes"] =
            [
                $"Thời lượng phải là bội số của {step} phút, tối đa 480 phút."
            ];
        }

        if (request.Price < 0)
        {
            errors["price"] =
                ["Giá không được âm."];
        }

        return errors.Count > 0 ? errors : null;
    }

    static void ApplyService(
        Service service,
        AdminServiceRequest request)
    {
        service.Name = request.Name.Trim();
        service.Description =
            request.Description?.Trim() ?? "";
        service.DurationMinutes = request.DurationMinutes;
        service.Price = request.Price;
        service.IsActive = request.IsActive;
    }

    static AdminServiceDto ToServiceDto(Service service) =>
        new(
            service.Id,
            service.Name,
            service.Description,
            service.DurationMinutes,
            service.Price,
            service.IsActive);

    // ==================== BOOKINGS ====================

    static void MapBookings(RouteGroupBuilder g)
    {
        // GET: Danh sách booking có phân trang.
        g.MapGet("/bookings",
            async (
                DateOnly from,
                DateOnly to,
                string? status,
                int? page,
                int? pageSize,
                AppDbContext db,
                CancellationToken ct) =>
            {
                // Kiểm tra khoảng ngày.
                if (to < from ||
                    to.DayNumber - from.DayNumber > 92)
                {
                    return Results.Problem(
                        "Khoảng ngày không hợp lệ (tối đa 92 ngày).",
                        statusCode: 400);
                }

                // Chuyển thời gian Việt Nam sang UTC.
                var fromUtc = AvailabilityService.ToUtc(
                    from,
                    TimeSpan.Zero);

                var toUtc = AvailabilityService.ToUtc(
                    to.AddDays(1),
                    TimeSpan.Zero);

                // Truy vấn chỉ đọc.
                var query = db.Bookings
                    .AsNoTracking()
                    .Include(b => b.Service)
                    .Where(b =>
                        b.StartUtc >= fromUtc &&
                        b.StartUtc < toUtc);

                // Lọc trạng thái.
                if (Enum.TryParse<BookingStatus>(
                    status,
                    out var bookingStatus))
                {
                    query = query.Where(
                        b => b.Status == bookingStatus);
                }

                // Thông số phân trang.
                var currentPage = Math.Max(page ?? 1, 1);

                var size = Math.Clamp(
                    pageSize ?? 20,
                    1,
                    100);

                // Phân trang bằng Skip và Take.
                var bookings = await query
                    .OrderBy(b => b.StartUtc)
                    .ThenBy(b => b.Id)
                    .Skip((currentPage - 1) * size)
                    .Take(size)
                    .ToListAsync(ct);

                var result = bookings
                    .Select(b => ToBookingDto(b))
                    .ToList();

                return Results.Ok(result);
            });

        // POST: Xác nhận booking.
        g.MapPost("/bookings/{id:guid}/confirm",
            async (
                Guid id,
                BookingActionRequest request,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var booking = await db.Bookings
                    .Include(b => b.Service)
                    .FirstOrDefaultAsync(
                        b => b.Id == id,
                        ct);

                if (booking is null)
                {
                    return Results.NotFound();
                }

                if (!TrySetVersion(
                    db,
                    booking,
                    request.Version))
                {
                    return Results.Problem(
                        "Phiên bản dữ liệu không hợp lệ.",
                        statusCode: 400);
                }

                if (booking.Status != BookingStatus.Pending)
                {
                    return Results.Problem(
                        "Chỉ xác nhận được đơn đang chờ xác nhận.",
                        statusCode: 409);
                }

                booking.Status = BookingStatus.Confirmed;

                QueueEmail(
                    db,
                    booking,
                    "Lịch chụp hình của bạn đã được xác nhận",
                    "Studio đã xác nhận lịch chụp của bạn. Hẹn gặp bạn đúng giờ nhé.");

                return await SaveAsync(
                    db,
                    booking,
                    ct);
            });

        // POST: Hủy booking.
        g.MapPost("/bookings/{id:guid}/cancel",
            async (
                Guid id,
                BookingActionRequest request,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var booking = await db.Bookings
                    .Include(b => b.Service)
                    .Include(b => b.Slots)
                    .FirstOrDefaultAsync(
                        b => b.Id == id,
                        ct);

                if (booking is null)
                {
                    return Results.NotFound();
                }

                if (!TrySetVersion(
                    db,
                    booking,
                    request.Version))
                {
                    return Results.Problem(
                        "Phiên bản dữ liệu không hợp lệ.",
                        statusCode: 400);
                }

                if (booking.Status is
                    BookingStatus.Cancelled or
                    BookingStatus.Completed)
                {
                    return Results.Problem(
                        "Đơn này không thể hủy.",
                        statusCode: 409);
                }

                booking.Status = BookingStatus.Cancelled;

                // Giải phóng các slot đã giữ.
                db.BookingSlots.RemoveRange(booking.Slots);

                var reason = (request.Reason ?? "").Trim();

                if (reason.Length > 200)
                {
                    reason = reason[..200];
                }

                QueueEmail(
                    db,
                    booking,
                    "Lịch chụp hình đã bị hủy",
                    "Rất tiếc, lịch chụp của bạn đã bị hủy." +
                    (reason == "" ? "" : " Lý do: " + reason));

                return await SaveAsync(
                    db,
                    booking,
                    ct);
            });
    }

    // ==================== CONCURRENCY ====================

    static bool TrySetVersion(
        AppDbContext db,
        Booking booking,
        string? version)
    {
        if (string.IsNullOrEmpty(version))
        {
            return false;
        }

        try
        {
            db.Entry(booking)
                .Property(b => b.Version)
                .OriginalValue = Convert.FromBase64String(version);

            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    static async Task<IResult> SaveAsync(
        AppDbContext db,
        Booking booking,
        CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);

            return Results.Ok(
                ToBookingDto(booking));
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(
                "Đơn vừa được thay đổi bởi người khác. Danh sách sẽ được tải lại.",
                statusCode: 409);
        }
    }

    // ==================== EMAIL ====================

    static void QueueEmail(
        AppDbContext db,
        Booking booking,
        string subject,
        string message)
    {
        var when = TimeZoneInfo.ConvertTimeFromUtc(
            booking.StartUtc,
            Vn).ToString("dd/MM/yyyy HH:mm");

        var body =
            $"<p>Xin chào {WebUtility.HtmlEncode(booking.CustomerName)},</p>" +
            $"<p>{WebUtility.HtmlEncode(message)}</p>" +
            $"<p><strong>{WebUtility.HtmlEncode(booking.Service.Name)}</strong>" +
            $"<br/>Thời gian: {when}</p>";

        db.EmailOutbox.Add(new EmailOutbox
        {
            To = booking.CustomerEmail,
            Subject = subject,
            Body = body
        });
    }

    static AdminBookingDto ToBookingDto(
        Booking booking) =>
        new(
            booking.Id,
            booking.Service.Name,
            booking.StartUtc,
            booking.EndUtc,
            booking.Status.ToString(),
            booking.CustomerName,
            booking.CustomerEmail,
            booking.CustomerPhone,
            booking.Note,
            Convert.ToBase64String(booking.Version));

    // ==================== WORKING HOURS ====================

    static void MapWorkingHours(RouteGroupBuilder g)
    {
        // GET: Danh sách giờ làm việc.
        g.MapGet("/working-hours",
            async (
                AppDbContext db,
                CancellationToken ct) =>
            {
                var hours = await db.WorkingHours
                    .AsNoTracking()
                    .OrderBy(w => w.Day)
                    .ThenBy(w => w.Start)
                    .ToListAsync(ct);

                var result = hours.Select(w =>
                    new WorkingHourDto(
                        (int)w.Day,
                        w.Start.ToString("HH:mm"),
                        w.End.ToString("HH:mm")));

                return Results.Ok(result);
            });

        // PUT: Cập nhật giờ làm việc.
        g.MapPut("/working-hours",
            async (
                List<WorkingHourDto> rows,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var parsed = new List<WorkingHour>();

                foreach (var row in rows)
                {
                    if (
                        row.Day is < 0 or > 6 ||
                        !TimeOnly.TryParseExact(
                            row.Start, "HH:mm", out var start) ||
                        !TimeOnly.TryParseExact(
                            row.End, "HH:mm", out var end) ||
                        start >= end)
                    {
                        return Results.Problem(
                            "Giờ làm việc không hợp lệ: giờ mở phải sớm hơn giờ đóng (định dạng HH:mm).",
                            statusCode: 400);
                    }

                    parsed.Add(new WorkingHour
                    {
                        Day = (DayOfWeek)row.Day,
                        Start = start,
                        End = end
                    });
                }

                if (parsed
                    .GroupBy(w => w.Day)
                    .Any(group => group.Count() > 1))
                {
                    return Results.Problem(
                        "Mỗi ngày chỉ được một khoảng giờ.",
                        statusCode: 400);
                }

                db.WorkingHours.RemoveRange(
                    await db.WorkingHours.ToListAsync(ct));

                db.WorkingHours.AddRange(parsed);

                await db.SaveChangesAsync(ct);

                return Results.NoContent();
            });
    }

    // ==================== TIME OFF ====================

    static void MapTimeOff(RouteGroupBuilder g)
    {
        // GET: Danh sách ngày nghỉ.
        g.MapGet("/time-off",
            async (
                AppDbContext db,
                CancellationToken ct) =>
            {
                var now = DateTime.UtcNow;

                var timeOffs = await db.TimeOffs
                    .AsNoTracking()
                    .Where(t => t.EndUtc > now)
                    .OrderBy(t => t.StartUtc)
                    .ToListAsync(ct);

                return Results.Ok(
                    timeOffs.Select(t => ToTimeOffDto(t)).ToList());
            });

        // POST: Thêm ngày nghỉ.
        g.MapPost("/time-off",
            async (
                TimeOffRequest request,
                AppDbContext db,
                CancellationToken ct) =>
            {
                if (request.ToDate < request.FromDate)
                {
                    return Results.Problem(
                        "Ngày kết thúc phải từ ngày bắt đầu trở đi.",
                        statusCode: 400);
                }

                var startUtc = AvailabilityService.ToUtc(
                    request.FromDate,
                    TimeSpan.Zero);

                var endUtc = AvailabilityService.ToUtc(
                    request.ToDate.AddDays(1),
                    TimeSpan.Zero);

                var timeOff = new TimeOff
                {
                    StartUtc = startUtc,
                    EndUtc = endUtc,
                    Reason = (request.Reason ?? "").Trim()
                };

                db.TimeOffs.Add(timeOff);

                await db.SaveChangesAsync(ct);

                // Tìm các booking bị ảnh hưởng.
                var conflicts = await db.Bookings
                    .AsNoTracking()
                    .Include(b => b.Service)
                    .Where(b =>
                        b.Status != BookingStatus.Cancelled &&
                        b.StartUtc < endUtc &&
                        b.EndUtc > startUtc)
                    .OrderBy(b => b.StartUtc)
                    .ToListAsync(ct);

                return Results.Ok(
                    new TimeOffResult(
                        ToTimeOffDto(timeOff),
                        conflicts
                            .Select(b => ToBookingDto(b))
                            .ToList()));
            });

        // DELETE: Xóa ngày nghỉ.
        g.MapDelete("/time-off/{id:int}",
            async (
                int id,
                AppDbContext db,
                CancellationToken ct) =>
            {
                var timeOff = await db.TimeOffs.FindAsync(
                    [id],
                    ct);

                if (timeOff is null)
                {
                    return Results.NotFound();
                }

                db.TimeOffs.Remove(timeOff);

                await db.SaveChangesAsync(ct);

                return Results.NoContent();
            });
    }

    static TimeOffDto ToTimeOffDto(TimeOff timeOff) =>
        new(
            timeOff.Id,
            DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    timeOff.StartUtc, Vn)),
            DateOnly.FromDateTime(
                TimeZoneInfo.ConvertTimeFromUtc(
                    timeOff.EndUtc.AddMinutes(-1), Vn)),
            timeOff.Reason);
}
