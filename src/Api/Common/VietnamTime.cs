public static class VietnamTime
{
    public const string ZoneId = "Asia/Ho_Chi_Minh";
    static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    public static DateTime ToUtc(DateOnly date, TimeSpan time) =>
        TimeZoneInfo.ConvertTimeToUtc(
            date.ToDateTime(TimeOnly.FromTimeSpan(time), DateTimeKind.Unspecified), Zone);

    public static DateTime FromUtc(DateTime time) =>
        TimeZoneInfo.ConvertTimeFromUtc(time, Zone);

    // Booking timestamps with no offset have historically been interpreted as UTC.
    public static DateTime NormalizeUtc(DateTime time) =>
        time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
