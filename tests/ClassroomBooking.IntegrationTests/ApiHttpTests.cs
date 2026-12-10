using System.Net;
using System.Net.Http.Json;
using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class ApiHttpTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid TeacherId = Guid.Parse("22222222-2222-4222-8222-222222222222");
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
        var response = await PostWithRoleAsync(client, $"/api/bookings/{booking.Id}/approve", UserRoles.Admin, AdminId, body: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var approved = await response.Content.ReadFromJsonAsync<BookingDto>();
        Assert.NotNull(approved);
        Assert.Equal(BookingStatuses.Approved, approved!.Status);
    }

    [Fact]
    public async Task CreateBooking_WhenSlotBusy_ReturnsConflictWithErrorCode()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var booking = await CreateBookingAsync(client);
        await PostWithRoleAsync(client, $"/api/bookings/{booking.Id}/approve", UserRoles.Admin, AdminId, body: null);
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

    [Fact]
    public async Task AnyRequest_ReturnsCorrelationIdHeader()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/classrooms");
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
    }

    [Fact]
    public async Task GetAllBookings_WhenStudent_ReturnsForbidden()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/bookings");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetBookings_WhenAnonymous_ReturnsUnauthorized()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/bookings");
        request.Headers.Add(TestAuthHandler.AnonymousHeader, "true");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ApproveBooking_WhenNotAdmin_ReturnsForbidden()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var booking = await CreateBookingAsync(client);
        var response = await PostWithRoleAsync(client, $"/api/bookings/{booking.Id}/approve", UserRoles.Teacher, TeacherId, body: null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateClassroom_WhenAdmin_ReturnsUpdatedRoom()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/classrooms/{RoomId}")
        {
            Content = JsonContent.Create(new UpdateClassroomRequest("А-101", "Корпус А", 40, "Лекционная"))
        };
        request.Headers.Add(TestAuthHandler.RoleHeader, UserRoles.Admin);
        request.Headers.Add(TestAuthHandler.UserIdHeader, AdminId.ToString());
        var response = await client.SendAsync(request);
        var room = await response.Content.ReadFromJsonAsync<ClassroomDto>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(40, room!.Capacity);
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
        return booking!;
    }

    private static Task<HttpResponseMessage> PostWithRoleAsync(
        HttpClient client,
        string url,
        string role,
        Guid userId,
        object? body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add(TestAuthHandler.RoleHeader, role);
        request.Headers.Add(TestAuthHandler.UserIdHeader, userId.ToString());
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return client.SendAsync(request);
    }

    [Fact]
    public async Task BlockAndUnblock_AdminFlow_ControlsAvailability()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);

        var blockResponse = await PostWithRoleAsync(client, $"/api/classrooms/{RoomId}/block",
            UserRoles.Admin, AdminId, new BlockSlotRequest(RoomId, start, end));
        Assert.Equal(HttpStatusCode.OK, blockResponse.StatusCode);
        var slot = await blockResponse.Content.ReadFromJsonAsync<ScheduleSlotDto>();

        var search = await client.GetFromJsonAsync<List<ClassroomDto>>(
            $"/api/classrooms?from={start:O}&to={end:O}");
        Assert.DoesNotContain(search!, room => room.Id == RoomId);

        var bookingResponse = await client.PostAsJsonAsync("/api/bookings",
            new CreateBookingRequest(StudentId, RoomId, start, end, "Lesson"));
        Assert.Equal(HttpStatusCode.Conflict, bookingResponse.StatusCode);

        var unblock = await PostWithRoleAsync(client, $"/api/classrooms/{RoomId}/unblock",
            UserRoles.Admin, AdminId, new UnblockSlotRequest(slot!.Id));
        Assert.Equal(HttpStatusCode.NoContent, unblock.StatusCode);
    }

    [Fact]
    public async Task BlockSlot_WhenStudent_ReturnsForbidden()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var start = DateTime.UtcNow.AddHours(1);
        var response = await PostWithRoleAsync(client, $"/api/classrooms/{RoomId}/block",
            UserRoles.Student, StudentId, new BlockSlotRequest(RoomId, start, start.AddHours(1)));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateClassroom_WhenDuplicate_ReturnsConflict()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/classrooms")
        {
            Content = JsonContent.Create(new CreateClassroomRequest("А-101", "Корпус А", 10, "Лекционная"))
        };
        request.Headers.Add(TestAuthHandler.RoleHeader, UserRoles.Admin);
        request.Headers.Add(TestAuthHandler.UserIdHeader, AdminId.ToString());
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(ErrorCodes.ClassroomAlreadyExists, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CreateBooking_WhenEndBeforeStart_ReturnsBadRequest()
    {
        using var factory = new ApiTestFactory();
        var client = factory.CreateClient();
        var start = DateTime.UtcNow.AddHours(2);
        var response = await client.PostAsJsonAsync(
            "/api/bookings",
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(-1), "Lesson"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(ErrorCodes.InvalidTimeInterval, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DataPersists_AcrossApplicationRestart()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"cb-persist-{Guid.NewGuid():N}.db");
        try
        {
            BookingDto booking;
            using (var factory = new ApiTestFactory(dbPath))
            {
                var client = factory.CreateClient();
                booking = await CreateBookingAsync(client);
            }
            // Второй запуск с тем же файлом БД
            using (var factory = new ApiTestFactory(dbPath))
            {
                var client = factory.CreateClient();
                var response = await client.GetAsync($"/api/bookings/{booking.Id}");
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var stored = await response.Content.ReadFromJsonAsync<BookingDto>();
                Assert.Equal(booking.Id, stored!.Id);
            }
        }
        finally
        {
            foreach (var suffix in new[] { "", "-journal", "-wal", "-shm" })
                if (File.Exists(dbPath + suffix)) File.Delete(dbPath + suffix);
        }
    }
}
