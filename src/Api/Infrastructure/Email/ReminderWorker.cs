public class ReminderWorker(IServiceScopeFactory sf, TimeProvider clock,
    IConfiguration config, ILogger<ReminderWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                using var scope = sf.CreateScope();
                var outbox = scope.ServiceProvider.GetRequiredService<EmailOutboxRepository>();
                var now = clock.GetUtcNow().UtcDateTime;
                var from = now.AddHours(23);
                var to = now.AddHours(25);
                var baseUrl = (config["App:PublicBaseUrl"] ?? "").TrimEnd('/');

                var due = await outbox.ListRemindersDueAsync(from, to, ct);

                foreach (var b in due)
                {
                    var local = VietnamTime.FromUtc(b.StartUtc);
                    outbox.Enqueue(new EmailOutbox
                    {
                        To = b.CustomerEmail,
                        Subject = "Nhắc lịch chụp hình vào ngày mai",
                        Body = $"""
                            Xin chào {b.CustomerName},

                            Nhắc bạn lịch chụp "{b.Service.Name}" lúc {local:HH:mm dd/MM/yyyy}.
                            Xem hoặc hủy lịch tại: {baseUrl}/manage/{b.ManageToken}
                            """,
                    });
                    b.ReminderSentUtc = now;   // lưu cùng lúc với email: không bao giờ nhắc hai lần
                }
                if (due.Count > 0) await outbox.SaveAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Reminder worker lỗi");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
