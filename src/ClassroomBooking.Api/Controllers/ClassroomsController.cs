using ClassroomBooking.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace ClassroomBooking.Api.Controllers;

[ApiController]
[Route("api/classrooms")]
public sealed class ClassroomsController : ControllerBase
{
    private readonly IClassroomService _classroomService;
    private readonly IScheduleQueryService _scheduleQueryService;

    public ClassroomsController(
        IClassroomService classroomService,
        IScheduleQueryService scheduleQueryService)
    {
        _classroomService = classroomService;
        _scheduleQueryService = scheduleQueryService;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClassroomDto>>> GetAll(
        [FromQuery] string? building,
        [FromQuery] string? type,
        [FromQuery] int? minCapacity,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var filter = new ClassroomFilter(building, type, minCapacity, status);
        var classrooms = await _classroomService.GetClassroomsAsync(filter, cancellationToken);
        return Ok(classrooms);
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClassroomDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var classroom = await _classroomService.GetClassroomAsync(id, cancellationToken);

        if (classroom is null)
        {
            throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
        }

        return Ok(classroom);
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}/schedule")]
    public async Task<ActionResult<IReadOnlyList<ScheduleSlotDto>>> GetSchedule(
        Guid id,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
    {
        var classroom = await _classroomService.GetClassroomAsync(id, cancellationToken);

        if (classroom is null)
        {
            throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
        }

        var slots = await _scheduleQueryService.GetClassroomSlotsAsync(id, from, to, cancellationToken);
        return Ok(slots);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<ClassroomDto>> Create(
        CreateClassroomRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _classroomService.CreateClassroomAsync(request, cancellationToken);
        return Created($"/api/classrooms/{created.Id}", created);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ClassroomDto>> Update(
        Guid id,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _classroomService.UpdateClassroomAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<ClassroomDto>> SetStatus(
        Guid id,
        UpdateClassroomStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _classroomService.SetClassroomStatusAsync(id, request.Status, cancellationToken);
        return Ok(updated);
    }
}
