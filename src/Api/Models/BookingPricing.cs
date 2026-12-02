public record BookingFeeDto(decimal? MakeupFee, decimal? OvertimePer10Minutes);
public record BookingFeeRequest(decimal MakeupFee, decimal OvertimePer10Minutes);

public record BookingQuoteDto(decimal BasePrice, decimal? MakeupFee, decimal? OvertimePer10Minutes,
    decimal? LoyaltyDiscount, bool TurnstileRequired)
{
    public decimal Total(bool makeup) => BasePrice - (LoyaltyDiscount ?? 0) + (makeup ? MakeupFee ?? 0 : 0);
}

public record BookingPriceDto(
    decimal? BasePrice, decimal? MakeupFee, decimal? OvertimePer10Minutes, decimal? LoyaltyDiscount,
    DateTime? ActualEndUtc, int OvertimeMinutes, int OvertimeBlocks, decimal? OvertimeFee, decimal? Total)
{
    public static BookingPriceDto From(Booking booking)
    {
        DateTime? actualEnd = booking.ActualMinutes is { } minutes ? booking.StartUtc.AddMinutes(minutes) : null;
        var extraMinutes = actualEnd is { } end
            ? Math.Max(0, (int)Math.Ceiling((end - booking.EndUtc).TotalMinutes))
            : 0;
        var blocks = (extraMinutes + 9) / 10;
        var overtimeFee = blocks == 0 ? 0 : booking.OvertimePer10Minutes * blocks;

        return new(booking.BasePrice, booking.MakeupFee, booking.OvertimePer10Minutes, booking.LoyaltyDiscount,
            actualEnd, extraMinutes, blocks, overtimeFee,
            booking.BasePrice - (booking.LoyaltyDiscount ?? 0) + (booking.MakeupFee ?? 0) + overtimeFee);
    }
}
