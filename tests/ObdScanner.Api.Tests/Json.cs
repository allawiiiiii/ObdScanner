using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace ObdScanner.Api.Tests;

public static class Json
{
    public static StringContent Content(string json) => new(json, Encoding.UTF8, "application/json");

    /// <summary>Checks both the status code and that the body is ProblemDetails.</summary>
    public static async Task AssertProblemAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal((int)expected, problem!.Status);
    }
}
