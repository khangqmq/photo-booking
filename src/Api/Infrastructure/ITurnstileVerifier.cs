public interface ITurnstileVerifier
{
    bool Required { get; }

    Task<bool> VerifyAsync(
        string? token,
        CancellationToken ct);
}
