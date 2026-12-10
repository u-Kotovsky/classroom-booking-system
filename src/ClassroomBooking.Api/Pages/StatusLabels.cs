using ClassroomBooking.Contracts;

namespace ClassroomBooking.Api.Pages;

public static class StatusLabels
{
    public static string Booking(string status) => status switch
    {
        BookingStatuses.Pending => "Ожидает подтверждения",
        BookingStatuses.Approved => "Подтверждена",
        BookingStatuses.Rejected => "Отклонена",
        BookingStatuses.Cancelled => "Отменена",
        _ => status
    };

    public static string Classroom(string status) => status switch
    {
        ClassroomStatuses.Available => "Доступна",
        ClassroomStatuses.Maintenance => "На обслуживании",
        ClassroomStatuses.Unavailable => "Недоступна",
        _ => status
    };

    public static string Slot(string status) => status switch
    {
        SlotStatuses.Free => "Свободен",
        SlotStatuses.Pending => "Ожидает подтверждения",
        SlotStatuses.Booked => "Забронирован",
        SlotStatuses.Blocked => "Заблокирован",
        _ => status
    };

    public static string Role(string role) => role switch
    {
        UserRoles.Student => "Студент",
        UserRoles.Teacher => "Преподаватель",
        UserRoles.Admin => "Администратор",
        _ => role
    };
}
