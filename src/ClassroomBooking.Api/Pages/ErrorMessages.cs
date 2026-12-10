using ClassroomBooking.Contracts;

namespace ClassroomBooking.Api.Pages;

public static class ErrorMessages
{
    public static string GetUserMessage(string errorCode) => errorCode switch
    {
        ErrorCodes.InvalidTimeInterval =>
            "Некорректный интервал: время окончания должно быть позже времени начала.",
        ErrorCodes.ScheduleConflict =>
            "Аудитория занята на выбранный интервал. Выберите другое время.",
        ErrorCodes.SlotAlreadyReserved =>
            "Временной слот уже занят другой заявкой.",
        ErrorCodes.SlotNotReserved =>
            "Указанный слот не найден или не соответствует заявке.",
        ErrorCodes.BookingNotFound =>
            "Заявка на бронирование не найдена.",
        ErrorCodes.BookingExpired =>
            "Интервал бронирования уже прошёл. Заявка не может быть обработана.",
        ErrorCodes.InvalidBookingStatus =>
            "Операция недоступна для текущего статуса заявки.",
        ErrorCodes.ClassroomNotFound =>
            "Аудитория не найдена.",
        ErrorCodes.ClassroomUnavailable =>
            "Аудитория недоступна для бронирования в выбранном состоянии.",
        ErrorCodes.ClassroomAlreadyExists =>
            "Аудитория с таким названием уже существует в этом здании.",
        ErrorCodes.InvalidClassroomStatus =>
            "Неизвестное состояние аудитории.",
        ErrorCodes.Forbidden =>
            "У вас недостаточно прав для выполнения этой операции.",
        ErrorCodes.UserNotFound =>
            "Пользователь не найден.",
        ErrorCodes.InvalidUserRole =>
            "Неизвестная роль пользователя.",
        ErrorCodes.InvalidRequest =>
            "Проверьте корректность введённых данных.",
        ErrorCodes.InternalError =>
            "Произошла внутренняя ошибка. Попробуйте позже.",
        ErrorCodes.StorageBusy =>
            "Сервер занят обработкой других запросов. Попробуйте через несколько секунд.",
        ErrorCodes.ConcurrencyConflict =>
            "Данные были изменены параллельно. Обновите страницу и повторите операцию.",
        _ =>
            $"Произошла ошибка ({errorCode}). Обратитесь к администратору."
    };
}
