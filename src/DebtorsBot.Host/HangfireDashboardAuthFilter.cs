using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Hangfire.Dashboard;

namespace DebtorsBot.Host;

internal sealed class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    private readonly IHostEnvironment _environment;
    private readonly HangfireDashboardOptions _options;

    public HangfireDashboardAuthFilter(IHostEnvironment environment, HangfireDashboardOptions options)
    {
        _environment = environment;
        _options = options;
    }

    public bool Authorize(DashboardContext context)
    {
        if (_environment.IsDevelopment())
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(_options.Username) || string.IsNullOrWhiteSpace(_options.Password))
        {
            return false;
        }

        var httpContext = context.GetHttpContext();
        var header = httpContext.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(header, out var auth) ||
            !string.Equals(auth.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(auth.Parameter))
        {
            httpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"Hangfire Dashboard\"";
            return false;
        }

        string credentials;
        try
        {
            credentials = Encoding.UTF8.GetString(Convert.FromBase64String(auth.Parameter));
        }
        catch (FormatException)
        {
            httpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"Hangfire Dashboard\"";
            return false;
        }

        var separator = credentials.IndexOf(':');
        if (separator < 0)
        {
            httpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"Hangfire Dashboard\"";
            return false;
        }

        var username = credentials[..separator];
        var password = credentials[(separator + 1)..];

        var usernameOk = string.Equals(username, _options.Username, StringComparison.Ordinal);
        var expectedPassword = Encoding.UTF8.GetBytes(_options.Password);
        var providedPassword = Encoding.UTF8.GetBytes(password);
        var passwordOk = expectedPassword.Length == providedPassword.Length &&
                         CryptographicOperations.FixedTimeEquals(expectedPassword, providedPassword);

        if (usernameOk && passwordOk)
        {
            return true;
        }

        httpContext.Response.Headers.WWWAuthenticate = "Basic realm=\"Hangfire Dashboard\"";
        return false;
    }
}
