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
    string Version)
{
    public static AdminBookingDto From(Booking booking) =>
        new(booking.Id, booking.Service.Name, booking.StartUtc, booking.EndUtc, booking.Status.ToString(),
            booking.CustomerName, booking.CustomerEmail, booking.CustomerPhone, booking.Note,
            Convert.ToBase64String(BitConverter.GetBytes(booking.Version)));
}

public record BookingActionRequest(
    string Version,
    string? Reason);

public record AdminBookingDetail(AdminBookingDto Booking, string? StudioNote, BookingPriceDto Pricing)
{
    public static AdminBookingDetail From(Booking booking) =>
        new(AdminBookingDto.From(booking), booking.StudioNote, BookingPriceDto.From(booking));
}

public record UpdateBookingDetailsRequest(string Version, string? StudioNote, DateTime? ActualEndUtc);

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
