using System.Net;
using System.Net.Http.Json;
using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class ApiHttpTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task GetClassrooms_ReturnsSeededRooms()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();

        var rooms = await client.GetFromJsonAsync<List<ClassroomDto>>("/api/classrooms");

        Assert.NotNull(rooms);
        Assert.Equal(4, rooms.Count);
    }

    [Fact]
    public async Task CreateAndApproveBooking_ReturnsApprovedStatus()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var booking = await CreateBookingAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/bookings/{booking.Id}/approve",
            new ApproveBookingRequest(booking.Id, AdminId));

        var approved = await response.Content.ReadFromJsonAsync<BookingDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(approved);
        Assert.Equal(BookingStatuses.Approved, approved.Status);
    }

    [Fact]
    public async Task CreateBooking_WhenSlotBusy_ReturnsConflictWithErrorCode()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var booking = await CreateBookingAsync(client);
        await client.PostAsJsonAsync(
            $"/api/bookings/{booking.Id}/approve",
            new ApproveBookingRequest(booking.Id, AdminId));

        var start = DateTime.UtcNow.AddHours(1);
        var response = await client.PostAsJsonAsync(
            "/api/bookings",
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Lesson"));

        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(ErrorCodes.ScheduleConflict, body);
    }

    [Fact]
    public async Task GetBooking_WhenMissing_ReturnsNotFound()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/bookings/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OpenApiDocument_IsPublished()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<BookingDto> CreateBookingAsync(HttpClient client)
    {
        var start = DateTime.UtcNow.AddHours(1);
        var response = await client.PostAsJsonAsync(
            "/api/bookings",
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Lesson"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await response.Content.ReadFromJsonAsync<BookingDto>();
        Assert.NotNull(booking);
        return booking;
    }

    [Fact]
    public async Task AnyRequest_ReturnsCorrelationIdHeader()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/classrooms");

        Assert.True(response.Headers.Contains("X-Correlation-Id"));
    }
}
