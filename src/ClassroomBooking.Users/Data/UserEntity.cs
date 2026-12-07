using ClassroomBooking.Contracts;

namespace ClassroomBooking.Users.Data;

public sealed class UserEntity
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = UserRoles.Student;
    public string PasswordHash { get; set; } = string.Empty;

    public UserDto ToDto() => new(Id, FullName, Email, Role);
}
