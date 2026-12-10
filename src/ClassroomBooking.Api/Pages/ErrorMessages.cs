using ClassroomBooking.Contracts;

namespace ClassroomBooking.Api.Pages
{
    public static class ErrorMessages
    {
        public static string GetUserMessage(string errorCode) => errorCode switch
        {
            ErrorCodes.ConcurrencyConflict =>
                "Операция не выполнена: данные были изменены параллельно. Обновите страницу.",

            ErrorCodes.InvalidBookingStatus =>
                "Операция недоступна для текущего статуса заявки.",

            ErrorCodes.ScheduleConflict =>
                "Аудитория занята на выбранный интервал.",

            ErrorCodes.SlotAlreadyReserved =>
                "Временной слот уже занят другой заявкой.",

            ErrorCodes.ClassroomUnavailable =>
                "Аудитория недоступна для выбранной операции.",

            _ => $"Ошибка: {errorCode}"
        };
    }
}
