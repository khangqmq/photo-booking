using System.Net.Http.Json;
using System.Text.Json;

public static class TestData
{
    static readonly TimeZoneInfo Vn = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateOnly VnDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Vn));

    // Thứ Hai cách hôm nay ít nhất `weeks` tuần (weeks >= 1 để luôn xa hơn 24 giờ)
    public static DateOnly MondayAhead(int weeks)
    {
        var today = VnDate(DateTime.UtcNow);
        var toMonday = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(toMonday + 7 * weeks);
    }

    public static DateTime MondayAt(int weeks, int hourVn, int minute = 0) =>
        AvailabilityService.ToUtc(MondayAhead(weeks), new TimeSpan(hourVn, minute, 0));

    public static object BookingRequest(
        int serviceId, DateTime startUtc,
        string name = "Khách Test", string email = "khach@example.com",
        string phone = "0901234567") =>
        new { serviceId, startUtc, customerName = name, customerEmail = email,
              customerPhone = phone, note = (string?)null, turnstileToken = "test-pass-token" };

    public static async Task<List<DateTime>> SlotsAsync(HttpClient client, DateTime startUtc, int serviceId)
    {
        var date = VnDate(startUtc).ToString("yyyy-MM-dd");
        return (await client.GetFromJsonAsync<List<DateTime>>(
            $"/api/availability?date={date}&serviceId={serviceId}"))!;
    }

    public static async Task SetCsrfAsync(
    HttpClient client)
{
    var result =
        await client.GetFromJsonAsync<JsonElement>(
            "/api/auth/csrf");

    var token = result
        .GetProperty("token")
        .GetString();

    client.DefaultRequestHeaders.Remove(
        "X-XSRF-TOKEN");

    client.DefaultRequestHeaders.Add(
        "X-XSRF-TOKEN",
        token);
}
}