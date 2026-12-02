using System.Text.Json;

public sealed class TurnstileVerifier(
    HttpClient http,
    IConfiguration configuration,
    IWebHostEnvironment environment) : ITurnstileVerifier
{
    public bool Required => !environment.IsDevelopment() || configuration.GetValue("Turnstile:Required", true);

    public async Task<bool> VerifyAsync(
        string? token,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)
            || token.Length > 2048)
        {
            return false;
        }

        var secret = configuration["Turnstile:SecretKey"];

        if (string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["secret"] = secret,
                ["response"] = token
            });

        try
        {
            using var response = await http.PostAsync(
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
                content,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var json = await response.Content
                .ReadAsStringAsync(ct);

            using var document = JsonDocument.Parse(json);

            return document.RootElement
                .GetProperty("success")
                .GetBoolean();
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (TaskCanceledException)
            when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
