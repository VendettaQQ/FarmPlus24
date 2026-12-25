using FarmPlus24.Models;

namespace FarmPlus24.Services;

public sealed class ReservationService
{
    private readonly AppStore _store;
    public ReservationService(AppStore store) => _store = store;

    public (bool Success, string Message, Reservation? Reservation) Create(string userId, string productId, TimeSpan duration)
    {
        _store.ExpireReservations();
        var product = _store.FindProduct(productId);
        if (_store.FindUser(userId) is null || product is null)
            return (false, "Пользователь или препарат не найден.", null);
        if (product.IsFictional)
            return (false, "Игровые предметы нельзя резервировать в аптечном каталоге.", null);
        int minimumMinutes = Math.Clamp(_store.Data.Settings.ReservationMinMinutes, 1, 10_080);
        int maximumMinutes = Math.Clamp(_store.Data.Settings.ReservationMaxMinutes, minimumMinutes, 10_080);
        if (duration < TimeSpan.FromMinutes(minimumMinutes) || duration > TimeSpan.FromMinutes(maximumMinutes))
            return (false, $"Срок резерва должен быть от {minimumMinutes} до {maximumMinutes} минут.", null);

        int reserved = _store.Data.Reservations
            .Where(r => r.ProductId == productId && r.Status == "Активна" && r.ExpiresAtUtc > DateTime.UtcNow)
            .Sum(r => r.Quantity);
        if (product.Stock - reserved < 1)
            return (false, "Нет свободного остатка для резервирования.", null);

        var reservation = new Reservation
        {
            UserId = userId,
            ProductId = productId,
            Quantity = 1,
            CreatedAtUtc = DateTime.UtcNow,
            ExpiresAtUtc = DateTime.UtcNow.Add(duration),
            Status = "Активна"
        };
        _store.Data.Reservations.Add(reservation);
        _store.Save();
        return (true, "Препарат зарезервирован. Покупку подтвердит сотрудник аптеки.", reservation);
    }

    public (bool Success, string Message) Cancel(string userId, string reservationId)
    {
        var reservation = _store.Data.Reservations.FirstOrDefault(r => r.Id == reservationId && r.UserId == userId);
        if (reservation is null) return (false, "Резерв не найден.");
        if (reservation.Status != "Активна") return (false, "Этот резерв уже обработан.");
        reservation.Status = "Отменена покупателем";
        _store.Save();
        return (true, "Резерв отменён.");
    }

    public (bool Success, string Message) Complete(string reservationId)
    {
        _store.ExpireReservations();
        var reservation = _store.Data.Reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation is null || reservation.Status != "Активна")
            return (false, "Активный резерв не найден или уже обработан.");
        var product = _store.FindProduct(reservation.ProductId);
        if (product is null) return (false, "Препарат не найден в каталоге.");
        if (product.Stock < reservation.Quantity) return (false, "Недостаточно остатка для подтверждения.");
        product.Stock -= reservation.Quantity;
        reservation.Status = "Выдано фармацевтом";
        _store.Save();
        return (true, "Резерв подтверждён, остаток обновлён.");
    }

    public (bool Success, string Message) StaffCancel(string reservationId)
    {
        var reservation = _store.Data.Reservations.FirstOrDefault(r => r.Id == reservationId);
        if (reservation is null) return (false, "Резерв не найден.");
        if (reservation.Status != "Активна") return (false, "Этот резерв уже обработан.");
        reservation.Status = "Отменена сотрудником";
        _store.Save();
        return (true, "Резерв отменён сотрудником.");
    }
}
