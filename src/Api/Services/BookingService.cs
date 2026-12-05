using System.Security.Cryptography;

public class BookingService(BookingRepository bookings, CatalogRepository catalog,
    AvailabilityService availability, ITurnstileVerifier turnstile, TimeProvider clock, IConfiguration config)
{
    public async Task<List<BookingDto>> ListForCustomerAsync(string customerId, CancellationToken ct) =>
        (await bookings.ListForCustomerAsync(customerId, ct)).Select(BookingDto.From).ToList();

    public async Task<CustomerBookingDetail?> FindForCustomerAsync(string customerId, Guid bookingId, CancellationToken ct)
    {
        var booking = await bookings.FindForCustomerAsync(customerId, bookingId, ct);
        return booking is null ? null : new(BookingDto.From(booking), booking.CustomerEmail, booking.CustomerPhone);
    }

    public async Task<BookingDto?> FindByTokenAsync(string token, CancellationToken ct)
    {
        var booking = await bookings.FindManageableAsync(token, ct);
        return booking is null ? null : BookingDto.From(booking);
    }

    public async Task<BookingQuoteDto?> GetQuoteAsync(int serviceId, string customerId, CancellationToken ct)
    {
        var service = await catalog.FindAsync(serviceId, ct);
        return service is { IsActive: true } ? await QuoteAsync(service.Price, customerId, ct) : null;
    }

    private async Task<BookingQuoteDto> QuoteAsync(decimal basePrice, string customerId, CancellationToken ct)
    {
        var fees = await catalog.GetBookingFeesAsync(ct);
        decimal? discount = await bookings.HasLoyaltyDiscountAvailableAsync(customerId, ct)
            ? decimal.Round(basePrice * 0.10m, 0, MidpointRounding.AwayFromZero)
            : null;
        return new(basePrice, fees.MakeupFee, fees.OvertimePer10Minutes, discount, turnstile.Required);
    }

    public async Task<Result<Booking>> CreateAsync(CreateBookingRequest request, string customerId,
        string customerEmail, CancellationToken ct)
    {
        if (turnstile.Required && !await turnstile.VerifyAsync(request.TurnstileToken, ct))
            return Result<Booking>.Fail("Xác minh CAPTCHA thất bại.", ErrorKind.Invalid);

        var service = await catalog.FindAsync(request.ServiceId, ct);
        if (service is null || !service.IsActive)
            return Result<Booking>.Fail("Gói chụp không tồn tại");

        await using var transaction = await bookings.BeginCustomerBookingAsync(customerId, ct);
        var quote = await QuoteAsync(service.Price, customerId, ct);
        if (request.Makeup && quote.MakeupFee is null)
            return Result<Booking>.Fail("Studio chưa mở đặt makeup.", ErrorKind.Invalid);
        if ((request.Makeup || request.ExpectedTotal.HasValue) &&
            (request.ExpectedTotal != quote.Total(request.Makeup) ||
                request.ExpectedOvertimePer10Minutes != quote.OvertimePer10Minutes))
            return Result<Booking>.Fail("Giá hoặc ưu đãi đã thay đổi. Vui lòng tải lại trang và kiểm tra tạm tính.",
                ErrorKind.Invalid);

        var startUtc = VietnamTime.NormalizeUtc(request.StartUtc);
        var localDate = DateOnly.FromDateTime(VietnamTime.FromUtc(startUtc));
        var slots = await availability.GetSlotsAsync(localDate, request.ServiceId, ct);
        if (!slots.Contains(startUtc))
            return Result<Booking>.Fail("Khung giờ này không còn trống");

        var booking = new Booking
        {
            ServiceId = request.ServiceId,
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(service.DurationMinutes),
            CustomerName = request.CustomerName.Trim(),
            CustomerId = customerId,
            CustomerEmail = customerEmail,
            CustomerPhone = request.CustomerPhone.Trim(),
            Note = request.Note,
            BasePrice = quote.BasePrice,
            LoyaltyDiscount = quote.LoyaltyDiscount,
            MakeupFee = request.Makeup ? quote.MakeupFee : null,
            OvertimePer10Minutes = request.ExpectedTotal.HasValue ? quote.OvertimePer10Minutes : null,
            ManageToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        };

        for (var slot = booking.StartUtc; slot < booking.EndUtc; slot = slot.AddMinutes(AvailabilityService.StepMinutes))
            booking.Slots.Add(new BookingSlot { SlotStartUtc = slot });

        var baseUrl = (config["App:PublicBaseUrl"] ?? "").TrimEnd('/');
        var email = new EmailOutbox
        {
            To = booking.CustomerEmail,
            Subject = "Xác nhận đặt lịch chụp hình",
            Body = $"""
                Xin chào {booking.CustomerName},

                Bạn đã đặt lịch "{service.Name}" lúc {VietnamTime.FromUtc(booking.StartUtc):HH:mm dd/MM/yyyy} (giờ Việt Nam).
                Xem hoặc hủy lịch tại: {baseUrl}/manage/{booking.ManageToken}
                """,
        };

        if (!await bookings.TryCreateAsync(booking, email, ct))
            return Result<Booking>.Fail("Vừa có người đặt khung giờ này");

        await transaction.CommitAsync(ct);
        return Result<Booking>.Ok(booking);
    }

    public async Task<Result<Booking>> CancelAsync(string token, CancellationToken ct)
    {
        var booking = await bookings.FindForCancellationAsync(token, ct);
        if (booking is null)
            return Result<Booking>.NotFound();
        if (booking.Status is BookingStatus.Cancelled or BookingStatus.Completed)
            return Result<Booking>.Fail("Đơn này không thể hủy");
        if (booking.StartUtc - clock.GetUtcNow().UtcDateTime < TimeSpan.FromHours(24))
            return Result<Booking>.Fail("Chỉ được hủy trước giờ chụp ít nhất 24 giờ");

        booking.Status = BookingStatus.Cancelled;
        var version = booking.Version;
        var saved = await bookings.TrySaveChangeAsync(booking, version, new EmailOutbox
        {
            To = booking.CustomerEmail,
            Subject = "Đã hủy lịch chụp hình",
            Body = $"Lịch chụp của bạn lúc {VietnamTime.FromUtc(booking.StartUtc):HH:mm dd/MM/yyyy} đã được hủy.",
        }, ct);
        return saved ? Result<Booking>.Ok(booking) : Result<Booking>.Fail("Lịch vừa được thay đổi. Vui lòng tải lại.");
    }
}
