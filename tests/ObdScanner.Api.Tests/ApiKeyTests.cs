using System.Net;
using System.Net.Http.Json;

namespace ObdScanner.Api.Tests;

[Collection("Api")]
public class ApiKeyTests(ApiFixture api)
{
    [Theory]
    [InlineData("/api/vehicles", null)]
    [InlineData("/api/sessions", null)]
    [InlineData("/api/vehicles", "wrong-key")]
    [InlineData("/api/sessions", "wrong-key")]
    public async Task Post_MissingOrWrongKey_ReturnsUnauthorized(string url, string? key)
    {
        var client = api.CreateClient();
        if (key is not null)
            client.DefaultRequestHeaders.Add(ApiKey.HeaderName, key);

        // The body is invalid too. 401 and not 400 shows that the key is checked first.
        var response = await client.PostAsJsonAsync(url, new { });

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_WithoutKey_IsAllowed()
    {
        var response = await api.CreateClient().GetAsync("/api/vehicles");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
