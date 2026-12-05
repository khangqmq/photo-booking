using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

public sealed class SupabaseGoogleAuth(HttpClient http, IConfiguration config)
{
    public bool Enabled => ProjectUrl is not null && CallbackUrl is not null &&
        !string.IsNullOrWhiteSpace(config["Supabase:PublishableKey"]);

    private Uri? ProjectUrl => ReadUrl(config["Supabase:Url"]) is { Scheme: "https", AbsolutePath: "/" } project &&
        project.Query.Length == 0 ? project : null;

    public Uri? CallbackUrl => ReadUrl(config["Supabase:CallbackUrl"]) is { } callback &&
        (callback.Scheme == "https" || callback.IsLoopback && callback.Scheme == "http") &&
        callback.AbsolutePath == CustomerGoogleController.CallbackPath && callback.Query.Length == 0 ? callback : null;

    public string AuthorizeUrl(string verifier)
    {
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return QueryHelpers.AddQueryString(new Uri(ProjectUrl!, "/auth/v1/authorize").AbsoluteUri,
            new Dictionary<string, string?>
            {
                ["provider"] = "google",
                ["redirect_to"] = CallbackUrl!.AbsoluteUri,
                ["code_challenge"] = challenge,
                ["code_challenge_method"] = "s256",
            });
    }

    public async Task<VerifiedGoogleUser?> ExchangeAsync(string code, string verifier, CancellationToken ct)
    {
        var requestUrl = new Uri(ProjectUrl!, "/auth/v1/token?grant_type=pkce");
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
        {
            Content = JsonContent.Create(new { auth_code = code, code_verifier = verifier }),
        };
        request.Headers.Add("apikey", config["Supabase:PublishableKey"]);

        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;

            var user = (await response.Content.ReadFromJsonAsync<TokenResponse>(ct))?.User;
            var identity = user?.Identities?.FirstOrDefault(value => value.Provider == "google")?.Data;
            return identity is { EmailVerified: true, Subject.Length: > 0 and <= 128, Email.Length: > 0 }
                && string.Equals(identity.Email, user?.Email, StringComparison.OrdinalIgnoreCase)
                ? new(identity.Subject, identity.Email, identity.FullName)
                : null;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException ||
            error is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private static Uri? ReadUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 ? uri : null;

    private sealed record TokenResponse(SupabaseUser? User);
    private sealed record SupabaseUser(string? Email, SupabaseIdentity[]? Identities);
    private sealed record SupabaseIdentity(string Provider, [property: JsonPropertyName("identity_data")] GoogleIdentity? Data);
    private sealed record GoogleIdentity(
        [property: JsonPropertyName("sub")] string? Subject,
        string? Email,
        [property: JsonPropertyName("email_verified")] bool EmailVerified,
        [property: JsonPropertyName("full_name")] string? FullName);
}
