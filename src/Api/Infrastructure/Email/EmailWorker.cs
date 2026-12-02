public class EmailWorker(IServiceScopeFactory sf, ILogger<EmailWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                using var scope = sf.CreateScope();
                var outbox = scope.ServiceProvider.GetRequiredService<EmailOutboxRepository>();
                var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
 
                var pending = await outbox.ListPendingAsync(ct);
 
                foreach (var m in pending)
                {
                    m.Attempts++;
                    try
                    {
                        await sender.SendAsync(m.To, m.Subject, m.Body, ct);
                        m.SentUtc = DateTime.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning(ex, "Gửi mail thất bại, id {Id}", m.Id);
                    }
                }
                await outbox.SaveAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Email worker lỗi");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }
}
