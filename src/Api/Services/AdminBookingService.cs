using System.Net;

public class AdminBookingService(BookingRepository repository, TimeProvider clock)
{
    public async Task<AdminBookingDetail?> FindAsync(Guid id, CancellationToken ct)
    {
        var booking = await repository.FindForAdminAsync(id, includeSlots: false, ct);
        return booking is null ? null : AdminBookingDetail.From(booking);
    }

    public async Task<Result<AdminBookingDetail>> UpdateDetailsAsync(
        Guid id, UpdateBookingDetailsRequest request, CancellationToken ct)
    {
        var booking = await repository.FindForAdminAsync(id, includeSlots: false, ct);
        if (booking is null) return Result<AdminBookingDetail>.NotFound();
        var version = ParseVersion(request.Version);
        if (version is null)
            return Result<AdminBookingDetail>.Fail("Phiên bản dữ liệu không hợp lệ.", ErrorKind.Invalid);

        var note = request.StudioNote?.Trim();
        if (note is { Length: > 1000 })
            return Result<AdminBookingDetail>.Fail("Ghi chú tối đa 1000 ký tự.", ErrorKind.Invalid);
        if (request.ActualEndUtc is { } end)
        {
            if (booking.Status != BookingStatus.Completed)
                return Result<AdminBookingDetail>.Fail("Hãy đánh dấu hoàn thành đơn trước khi nhập giờ kết thúc.");

            var elapsed = end - booking.StartUtc;
            if (end.Kind != DateTimeKind.Utc || elapsed.Ticks % TimeSpan.TicksPerMinute != 0)
                return Result<AdminBookingDetail>.Fail("Giờ kết thúc phải là giờ UTC chính xác đến phút.", ErrorKind.Invalid);
            if (elapsed <= TimeSpan.Zero || elapsed > TimeSpan.FromDays(1))
                return Result<AdminBookingDetail>.Fail(
                    "Giờ kết thúc phải sau giờ bắt đầu và trong vòng 24 giờ.", ErrorKind.Invalid);
            if (end > clock.GetUtcNow().UtcDateTime)
                return Result<AdminBookingDetail>.Fail("Giờ kết thúc thực tế không thể ở tương lai.");

            booking.ActualMinutes = (int)elapsed.TotalMinutes;
            booking.RecognizedRevenue = BookingPriceDto.From(booking).Total;
        }

        booking.StudioNote = string.IsNullOrEmpty(note) ? null : note;
        return await repository.TrySaveChangeAsync(booking, version.Value, email: null, ct)
            ? Result<AdminBookingDetail>.Ok(AdminBookingDetail.From(booking))
            : Result<AdminBookingDetail>.Fail("Đơn vừa được thay đổi bởi người khác. Vui lòng tải lại.");
    }

    public async Task<Result<List<AdminBookingDto>>> ListAsync(DateOnly from, DateOnly to,
        string? status, int? page, int? pageSize, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 92)
            return Result<List<AdminBookingDto>>.Fail("Khoảng ngày không hợp lệ (tối đa 92 ngày).", ErrorKind.Invalid);

        var fromUtc = VietnamTime.ToUtc(from, TimeSpan.Zero);
        var toUtc = VietnamTime.ToUtc(to.AddDays(1), TimeSpan.Zero);
        var parsed = Enum.TryParse<BookingStatus>(status, out var bookingStatus)
            ? bookingStatus : (BookingStatus?)null;
        var bookings = await repository.ListAsync(fromUtc, toUtc, parsed,
            Math.Max(page ?? 1, 1), Math.Clamp(pageSize ?? 20, 1, 100), ct);

        return Result<List<AdminBookingDto>>.Ok(bookings.Select(AdminBookingDto.From).ToList());
    }

    public Task<Result<AdminBookingDto>> ConfirmAsync(Guid id, BookingActionRequest request, CancellationToken ct) =>
        ChangeStatusAsync(id, request, BookingStatus.Confirmed, ct);

    public Task<Result<AdminBookingDto>> CancelAsync(Guid id, BookingActionRequest request, CancellationToken ct) =>
        ChangeStatusAsync(id, request, BookingStatus.Cancelled, ct);

    public Task<Result<AdminBookingDto>> CompleteAsync(Guid id, BookingActionRequest request, CancellationToken ct) =>
        ChangeStatusAsync(id, request, BookingStatus.Completed, ct);

    public async Task<Result<RevenueDto>> RevenueAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (from == DateOnly.MinValue || to == DateOnly.MaxValue || to < from || to.DayNumber - from.DayNumber >= 366)
            return Result<RevenueDto>.Fail("Khoảng ngày không hợp lệ (tối đa 366 ngày).", ErrorKind.Invalid);

        var daily = await repository.ListRevenueAsync(
            VietnamTime.ToUtc(from, TimeSpan.Zero), VietnamTime.ToUtc(to.AddDays(1), TimeSpan.Zero), ct);
        return Result<RevenueDto>.Ok(new(daily.Sum(day => day.Revenue), daily.Sum(day => day.CompletedCount),
            daily.Sum(day => day.UnpricedCount), daily));
    }

    async Task<Result<AdminBookingDto>> ChangeStatusAsync(Guid id, BookingActionRequest request,
        BookingStatus status, CancellationToken ct)
    {
        var isCancellation = status == BookingStatus.Cancelled;
        var booking = await repository.FindForAdminAsync(id, includeSlots: isCancellation, ct);
        if (booking is null) return Result<AdminBookingDto>.NotFound();

        var version = ParseVersion(request.Version);
        if (version is null)
            return Result<AdminBookingDto>.Fail("Phiên bản dữ liệu không hợp lệ.", ErrorKind.Invalid);

        EmailOutbox? email = null;
        if (isCancellation)
        {
            if (booking.Status is BookingStatus.Cancelled or BookingStatus.Completed)
                return Result<AdminBookingDto>.Fail("Đơn này không thể hủy.");

            var reason = (request.Reason ?? "").Trim();
            if (reason.Length > 200) reason = reason[..200];
            email = CreateEmail(booking, "Lịch chụp hình đã bị hủy",
                "Rất tiếc, lịch chụp của bạn đã bị hủy." + (reason == "" ? "" : " Lý do: " + reason));
        }
        else if (status == BookingStatus.Completed)
        {
            if (booking.Status != BookingStatus.Confirmed || booking.StartUtc > clock.GetUtcNow().UtcDateTime)
                return Result<AdminBookingDto>.Fail("Chỉ hoàn thành đơn đã xác nhận khi đã đến giờ chụp.");
            booking.RecognizedRevenue = BookingPriceDto.From(booking).Total;
        }
        else
        {
            if (booking.Status != BookingStatus.Pending)
                return Result<AdminBookingDto>.Fail("Chỉ xác nhận được đơn đang chờ xác nhận.");

            email = CreateEmail(booking, "Lịch chụp hình của bạn đã được xác nhận",
                "Studio đã xác nhận lịch chụp của bạn. Hẹn gặp bạn đúng giờ nhé.");
        }

        booking.Status = status;
        return await repository.TrySaveChangeAsync(booking, version.Value, email, ct)
            ? Result<AdminBookingDto>.Ok(AdminBookingDto.From(booking))
            : Result<AdminBookingDto>.Fail("Đơn vừa được thay đổi bởi người khác. Danh sách sẽ được tải lại.");
    }

    static uint? ParseVersion(string? version)
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        return version is not null && Convert.TryFromBase64String(version, bytes, out var length)
            && length == bytes.Length ? BitConverter.ToUInt32(bytes) : null;
    }

    static EmailOutbox CreateEmail(Booking booking, string subject, string message) =>
        new()
        {
            To = booking.CustomerEmail,
            Subject = subject,
            Body = $"<p>Xin chào {WebUtility.HtmlEncode(booking.CustomerName)},</p>" +
                $"<p>{WebUtility.HtmlEncode(message)}</p>" +
                $"<p><strong>{WebUtility.HtmlEncode(booking.Service.Name)}</strong>" +
                $"<br/>Thời gian: {VietnamTime.FromUtc(booking.StartUtc):dd/MM/yyyy HH:mm}</p>"
        };
}
