public sealed class FakeTurnstileVerifier
    : ITurnstileVerifier
{
    public bool Required => true;

    public Task<bool> VerifyAsync(
        string? token,
        CancellationToken ct)
    {
        return Task.FromResult(
            token == "test-pass-token");
    }
}
