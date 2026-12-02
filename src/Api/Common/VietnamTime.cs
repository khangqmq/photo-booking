public static class VietnamTime
{
    static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateTime ToUtc(DateOnly date, TimeSpan time) =>
        TimeZoneInfo.ConvertTimeToUtc(
            date.ToDateTime(TimeOnly.FromTimeSpan(time), DateTimeKind.Unspecified), Zone);

    public static DateTime FromUtc(DateTime time) =>
        TimeZoneInfo.ConvertTimeFromUtc(time, Zone);
}
