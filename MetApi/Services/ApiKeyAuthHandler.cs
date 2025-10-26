using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace MetApi.Services;

internal sealed class ApiKeyAuthHandler(IOptionsMonitor<ApiKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<ApiKeyOptions>(options, logger, encoder)
{
    const string CONFIG_KEY = "ApiKey";

    readonly IConfiguration _configuration = configuration;

    static bool SecureVerifyKey(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            return false;
        if (a.Length != b.Length)
            return false;
        return CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(a),
            System.Text.Encoding.UTF8.GetBytes(b));
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Skip preflight OPTIONS (cors) checks in this handler.
        if (Context.Request.Method == "OPTIONS")
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }
        // Get the sent-in API key from header.
        if (!Context.Request.Headers.TryGetValue(ApiKeyOptions.NAME_HEADER, out StringValues apiKeyHeader))
        {
            return Task.FromResult(AuthenticateResult.Fail("API Key missing!"));
        }
        // ThoBa note: avoid leaking timing information during string comparison by forcing constant-time comparison!
        if (!SecureVerifyKey(_configuration[CONFIG_KEY], apiKeyHeader))
        {
            return Task.FromResult(AuthenticateResult.Fail("API Key invalid!"));
        }
        // TODO ThoBa: add app specific (role-based?) claims as given by app specs!
        ClaimsIdentity identity = new([new Claim("ApiKey", "valid-key")], Options.Scheme);
        AuthenticationTicket ticket = new(new(identity), Options.Scheme);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    internal const string SCHEMA_DEFAULT = "Met_Api_Key";
    internal const string NAME_HEADER = "MET-API-KEY";

    public string Scheme => SCHEMA_DEFAULT;

    public string AuthenticationType = SCHEMA_DEFAULT;

    /// <summary>
    /// Name of the request header that transports the API key.
    /// </summary>
    public string HeaderName => NAME_HEADER;
}
