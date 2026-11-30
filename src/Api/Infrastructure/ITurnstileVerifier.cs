public interface ITurnstileVerifier
{
    Task<bool> VerifyAsync(
        string? token,
        CancellationToken ct);
}