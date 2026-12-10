using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class CookieAuthHttpTests
{
    [Fact]
    public async Task Login_WithValidCredentials_IssuesCookieAndGrantsAccess()
    {
        using var factory = new ApiTestFactory(useTestAuth: false);
        var (client, token) = await GetLoginFormAsync(factory);
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "admin@edu.local",
            ["Password"] = "Admin123!",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith(".AspNetCore.Cookies"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/bookings")).StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_DoesNotGrantAccess()
    {
        using var factory = new ApiTestFactory(useTestAuth: false);
        var (client, token) = await GetLoginFormAsync(factory);
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "admin@edu.local",
            ["Password"] = "Wrong123!",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/bookings")).StatusCode);
    }

    [Fact]
    public async Task ProtectedPage_WhenAnonymous_RedirectsToLogin()
    {
        using var factory = new ApiTestFactory(useTestAuth: false);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync("/MyBookings");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    private static async Task<(HttpClient Client, string Token)> GetLoginFormAsync(ApiTestFactory factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var html = await client.GetStringAsync("/Account/Login");
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success);
        return (client, match.Groups[1].Value);
    }

    [Theory]
    [InlineData("admin@edu.local", "Admin123!", "/api/bookings", HttpStatusCode.OK)]
    [InlineData("ivanov@edu.local", "Teacher123!", "/api/classrooms", HttpStatusCode.OK)]
    [InlineData("petrov@edu.local", "Student123!", "/api/classrooms", HttpStatusCode.OK)]
    public async Task Login_WithValidCredentials_ForEachRole_GrantsAccess(
    string email, string password, string url, HttpStatusCode expected)
    {
        using var factory = new ApiTestFactory(useTestAuth: false);
        var (client, token) = await GetLoginFormAsync(factory);
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var apiResponse = await client.GetAsync(url);
        Assert.Equal(expected, apiResponse.StatusCode);
    }
}
