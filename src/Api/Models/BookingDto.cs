using System.Text.Json.Serialization;

public record BookingDto(Guid Id, int ServiceId, string? ServiceName,
    DateTime StartUtc, DateTime EndUtc, string Status, string CustomerName, string? Note)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ManageToken { get; init; }
    public string? StudioNote { get; init; }
    public BookingPriceDto? Pricing { get; init; }

    public static BookingDto From(Booking b) => new(
        b.Id, b.ServiceId, b.Service?.Name, b.StartUtc, b.EndUtc,
        b.Status.ToString(), b.CustomerName, b.Note)
    {
        StudioNote = b.StudioNote,
        Pricing = BookingPriceDto.From(b)
    };
}

public record CustomerBookingDetail(BookingDto Booking, string CustomerEmail, string CustomerPhone);
