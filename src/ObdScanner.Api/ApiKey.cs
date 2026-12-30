using System.Security.Cryptography;
using System.Text;

namespace ObdScanner.Api;

public static class ApiKey
{
    public const string HeaderName = "X-Api-Key";

    /// <summary>
    /// Requires the API key for every POST. Runs before the endpoints,
    /// so a request without the key is rejected before its body is read.
    /// </summary>
    public static void UseApiKeyForPost(this WebApplication app)
    {
        var configuredKey = app.Configuration["ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
            throw new InvalidOperationException("ApiKey is missing. Set it with user-secrets or an environment variable.");

        var expected = Encoding.UTF8.GetBytes(configuredKey);

        app.Use(async (context, next) =>
        {
            var received = Encoding.UTF8.GetBytes(context.Request.Headers[HeaderName].ToString());

            // FixedTimeEquals takes the same time wherever the keys differ,
            // so the response time gives no clues about the key.
            if (HttpMethods.IsPost(context.Request.Method) && !CryptographicOperations.FixedTimeEquals(received, expected))
            {
                await Results.Problem($"Missing or wrong {HeaderName} header.", statusCode: StatusCodes.Status401Unauthorized)
                    .ExecuteAsync(context);
                return;
            }

            await next(context);
        });
    }
}
