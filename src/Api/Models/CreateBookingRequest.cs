public record CreateBookingRequest(
    int ServiceId,
    DateTime StartUtc,
    string CustomerName,
    string CustomerPhone,
    string? Note,
    bool Makeup = false,
    decimal? ExpectedTotal = null,
    decimal? ExpectedOvertimePer10Minutes = null);
