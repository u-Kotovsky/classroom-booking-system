using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ClassroomBooking.Api.Infrastructure;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class WebUiTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly OrganizationTime OrgTime = new("Europe/Moscow");

    [Fact]
    public async Task Index_WithOrgLocalTimeRange_ExcludesBusyRoom()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var start = DateTime.UtcNow.AddHours(2);
        var booking = await CreateBookingAsync(client, start, start.AddHours(1));
        await ApproveAsync(client, booking.Id);

        var html = await GetHtmlAsync(client,
            $"/?StartTime={LocalInput(start)}&EndTime={LocalInput(start.AddHours(1))}");

        Assert.DoesNotContain("А-101", html);
        Assert.Contains("А-205", html);
    }

    [Fact]
    public async Task Index_WithHalfOpenRange_ShowsValidationMessage()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var response = await client.GetAsync($"/?StartTime={LocalInput(DateTime.UtcNow.AddHours(1))}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("Укажите обе границы интервала", html);
        Assert.Contains("А-101", html);
    }

    [Fact]
    public async Task Index_WithInvertedRange_ShowsValidationMessage()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var html = await GetHtmlAsync(client,
            $"/?StartTime={LocalInput(DateTime.UtcNow.AddHours(3))}&EndTime={LocalInput(DateTime.UtcNow.AddHours(2))}");
        Assert.Contains("Время окончания должно быть позже времени начала", html);
    }

    [Fact]
    public async Task ClassroomPage_DefaultStartTime_UsesSingleTimeZoneConversion()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var html = await GetHtmlAsync(client, $"/Classroom/{RoomId}");
        var input = Regex.Match(html, "<input[^>]*name=\"StartTime\"[^>]*>");
        Assert.True(input.Success);
        var value = Regex.Match(input.Value, "value=\"([^\"]+)\"");
        Assert.True(value.Success);
        var local = DateTime.Parse(value.Groups[1].Value, CultureInfo.InvariantCulture);
        var utc = OrgTime.ToUtc(local);
        Assert.True(Math.Abs((utc - DateTime.UtcNow.AddHours(1)).TotalMinutes) < 10);
    }

    [Fact]
    public async Task ClassroomPage_BookingConflict_PreservesPostedValues()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var start = DateTime.UtcNow.AddHours(2);
        var booking = await CreateBookingAsync(client, start, start.AddHours(1));
        await ApproveAsync(client, booking.Id);

        var token = await GetTokenAsync(client, $"/Classroom/{RoomId}");
        var purpose = "Семинар по физике";
        var response = await PostFormAsync(client, $"/Classroom/{RoomId}?handler=Book", token,
            ("StartTime", LocalInput(start)),
            ("EndTime", LocalInput(start.AddHours(1))),
            ("Purpose", purpose));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("Аудитория занята на выбранный интервал", html);
        Assert.Contains(purpose, html);
    }

    [Fact]
    public async Task ClassroomPage_HalfOpenScheduleFilter_ReturnsOkWithMessage()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var response = await client.GetAsync($"/Classroom/{RoomId}?ScheduleFrom=2026-12-11");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Укажите обе даты", await ReadHtmlAsync(response));
    }

    [Fact]
    public async Task ClassroomPage_ScheduleDays_AreInChronologicalOrder()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        await BlockAsync(client,
            new DateTime(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 31, 11, 0, 0, DateTimeKind.Utc));
        await BlockAsync(client,
            new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2027, 1, 1, 11, 0, 0, DateTimeKind.Utc));

        var html = await GetHtmlAsync(client, $"/Classroom/{RoomId}");
        var first = html.IndexOf("31.12.2026", StringComparison.Ordinal);
        var second = html.IndexOf("01.01.2027", StringComparison.Ordinal);
        Assert.True(first >= 0 && second >= 0);
        Assert.True(first < second);
    }

    [Fact]
    public async Task AdminBlocks_WhenStudent_ReturnsForbidden()
    {
        // TestAuthHandler не задаёт cookie-редирект: отказ в доступе — 403.
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory);
        var response = await client.GetAsync("/Admin/Blocks");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminBlocks_BlockAndUnblock_ManagesSchedule()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        var token = await GetTokenAsync(client, "/Admin/Blocks");
        var start = DateTime.UtcNow.AddHours(2);

        var block = await PostFormAsync(client, "/Admin/Blocks?handler=Block", token,
            ("BlockClassroomId", RoomId.ToString()),
            ("BlockStartTime", LocalInput(start)),
            ("BlockEndTime", LocalInput(start.AddHours(1))));
        Assert.Equal(HttpStatusCode.Redirect, block.StatusCode);

        var blocksHtml = await GetHtmlAsync(client, "/Admin/Blocks");
        Assert.Contains("Разблокировать", blocksHtml);
        var scheduleHtml = await GetHtmlAsync(client, $"/Classroom/{RoomId}");
        Assert.Contains("Заблокирован", scheduleHtml);

        var slotMatch = Regex.Match(blocksHtml, "name=\"slotId\" value=\"([^\"]+)\"");
        Assert.True(slotMatch.Success);
        var unblock = await PostFormAsync(client, "/Admin/Blocks?handler=Unblock", token,
            ("classroomId", RoomId.ToString()),
            ("slotId", slotMatch.Groups[1].Value));
        Assert.Equal(HttpStatusCode.Redirect, unblock.StatusCode);

        var after = await GetHtmlAsync(client, "/Admin/Blocks");
        Assert.Contains("Заблокированных интервалов нет", after);
    }

    [Fact]
    public async Task AdminBlocks_OverApprovedBooking_ShowsConflictAndPreservesInput()
    {
        using var factory = new ApiTestFactory();
        var student = CreateClient(factory);
        var start = DateTime.UtcNow.AddHours(2);
        var booking = await CreateBookingAsync(student, start, start.AddHours(1));
        await ApproveAsync(student, booking.Id);

        var admin = CreateClient(factory, UserRoles.Admin);
        var token = await GetTokenAsync(admin, "/Admin/Blocks");
        var response = await PostFormAsync(admin, "/Admin/Blocks?handler=Block", token,
            ("BlockClassroomId", RoomId.ToString()),
            ("BlockStartTime", LocalInput(start)),
            ("BlockEndTime", LocalInput(start.AddHours(1))));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("Аудитория занята на выбранный интервал", html);
        Assert.Contains(LocalInput(start), html);
    }

    [Fact]
    public async Task AdminBookings_InvalidPagination_ReturnsOk()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync("/Admin/Bookings?PageSize=0&CurrentPage=-5")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync("/Admin/Bookings?PageSize=1000&CurrentPage=999999")).StatusCode);
    }

    [Fact]
    public async Task AdminBookings_DateFilter_UsesOrganizationTimeZone()
    {
        using var factory = new ApiTestFactory();
        var student = CreateClient(factory);
        var admin = CreateClient(factory, UserRoles.Admin);
        var targetDate = OrgTime.ToOrg(DateTime.UtcNow).Date.AddDays(2);
        var startUtc = OrgTime.ToUtc(targetDate.AddMinutes(30));
        var marker = "МаркерФильтраДат";
        await CreateBookingAsync(student, startUtc, startUtc.AddHours(1), marker);

        var included = await GetHtmlAsync(admin,
            $"/Admin/Bookings?FilterFrom={targetDate:yyyy-MM-dd}&FilterTo={targetDate:yyyy-MM-dd}");
        Assert.Contains(marker, included);

        var excluded = await GetHtmlAsync(admin,
            $"/Admin/Bookings?FilterTo={targetDate.AddDays(-1):yyyy-MM-dd}");
        Assert.DoesNotContain(marker, excluded);
    }

    [Fact]
    public async Task AdminClassrooms_UpdateWithEmptyName_ShowsErrorAndPreservesInput()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        var token = await GetTokenAsync(client, "/Admin/Classrooms");
        var response = await PostFormAsync(client, "/Admin/Classrooms?handler=Update", token,
            ("EditId", RoomId.ToString()),
            ("EditName", ""),
            ("EditBuilding", "Корпус А"),
            ("EditCapacity", "30"),
            ("EditType", "Лекционная"),
            ("EditEquipment", "HDMI"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("Название должно быть от 1 до 64 символов", html);
        Assert.Contains("HDMI", html);
    }

    [Fact]
    public async Task AdminClassrooms_CreateDuplicate_PreservesInput()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        var token = await GetTokenAsync(client, "/Admin/Classrooms");
        var response = await PostFormAsync(client, "/Admin/Classrooms?handler=Create", token,
            ("Name", "А-101"),
            ("Building", "Корпус А"),
            ("Capacity", "10"),
            ("Type", "Лекционная"),
            ("Equipment", "Проектор"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("уже существует", html);
        Assert.Contains("Проектор", html);
    }

    [Fact]
    public async Task AdminUsers_CreateDuplicate_PreservesInput()
    {
        using var factory = new ApiTestFactory();
        var client = CreateClient(factory, UserRoles.Admin);
        var token = await GetTokenAsync(client, "/Admin/Users");
        var response = await PostFormAsync(client, "/Admin/Users?handler=Create", token,
            ("FullName", "Дубль П.П."),
            ("Email", "petrov@edu.local"),
            ("Role", UserRoles.Student),
            ("Password", "Pass123!"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await ReadHtmlAsync(response);
        Assert.Contains("Проверьте корректность введённых данных", html);
        Assert.Contains("Дубль П.П.", html);
    }

    private static HttpClient CreateClient(ApiTestFactory factory, string? role = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (role is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, AdminId.ToString());
        }
        return client;
    }

    private static string LocalInput(DateTime utc) =>
        OrgTime.ToOrg(utc).ToString("yyyy-MM-ddTHH:mm");

    // HtmlEncoder по умолчанию кодирует кириллицу как &#x…; — декодируем перед проверками.
    private static async Task<string> GetHtmlAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(url));

    private static async Task<string> ReadHtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static async Task<string> GetTokenAsync(HttpClient client, string url)
    {
        var html = await GetHtmlAsync(client, url);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success);
        return match.Groups[1].Value;
    }

    private static Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string url, string token, params (string Key, string Value)[] fields)
    {
        var form = new Dictionary<string, string> { ["__RequestVerificationToken"] = token };
        foreach (var (key, value) in fields)
        {
            form[key] = value;
        }
        return client.PostAsync(url, new FormUrlEncodedContent(form));
    }

    private static async Task<BookingDto> CreateBookingAsync(
        HttpClient client, DateTime startUtc, DateTime endUtc, string purpose = "Занятие")
    {
        var response = await client.PostAsJsonAsync("/api/bookings",
            new CreateBookingRequest(StudentId, RoomId, startUtc, endUtc, purpose));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookingDto>())!;
    }

    private static async Task ApproveAsync(HttpClient client, Guid bookingId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{bookingId}/approve");
        request.Headers.Add(TestAuthHandler.RoleHeader, UserRoles.Admin);
        request.Headers.Add(TestAuthHandler.UserIdHeader, AdminId.ToString());
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task BlockAsync(HttpClient client, DateTime startUtc, DateTime endUtc)
    {
        var response = await client.PostAsJsonAsync($"/api/classrooms/{RoomId}/block",
            new BlockSlotRequest(RoomId, startUtc, endUtc));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
