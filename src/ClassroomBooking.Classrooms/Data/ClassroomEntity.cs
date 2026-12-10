using ClassroomBooking.Contracts;

namespace ClassroomBooking.Classrooms.Data;

public sealed class ClassroomEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
    public string NameKey { get; set; } = string.Empty;

    public string Building { get; set; } = string.Empty;
    public string BuildingKey { get; set; } = string.Empty;

    public int Capacity { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Status { get; set; } = ClassroomStatuses.Available;

    public string Equipment { get; set; } = string.Empty;

    public ClassroomDto ToDto() => new(
        Id,
        Name,
        Building,
        Capacity,
        Type,
        Status,
        Equipment);
}
