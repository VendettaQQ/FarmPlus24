using FarmPlus24.Models;

namespace FarmPlus24.Services;

public static class DataIntegrityChecker
{
    public static List<string> Validate(StoreData data)
    {
        var errors = new List<string>();
        CheckUnique(data.Users.Select(u => u.Id), "Идентификаторы пользователей", errors);
        CheckUnique(data.Users.Select(u => u.Username.ToLowerInvariant()), "Логины пользователей", errors);
        CheckUnique(data.Products.Select(p => p.Id), "Идентификаторы каталога", errors);
        CheckUnique(data.Cases.Select(c => c.Id), "Идентификаторы аптечек", errors);

        var settings = data.Settings ?? new AppSettings();
        if (settings.StartingBalance is < 0 or > 1_000_000_000) errors.Add("Стартовый баланс должен быть от 0 до 1 000 000 000 FC.");
        if (settings.SalePercent is < 1 or > 100) errors.Add("Процент продажи должен быть от 1 до 100.");
        if (settings.ReservationMinMinutes is < 1 or > 10_080 || settings.ReservationMaxMinutes < settings.ReservationMinMinutes || settings.ReservationMaxMinutes > 10_080)
            errors.Add("Диапазон резервирования должен находиться в пределах от 1 до 10080 минут.");
        if (new[] { settings.FirstCaseBonus, settings.FiveCasesBonus, settings.TenCasesBonus, settings.FirstUpgradeBonus, settings.FirstSaleBonus }.Any(x => x is < 0 or > 1_000_000))
            errors.Add("Бонусы достижений должны быть от 0 до 1 000 000 FC.");

        var userIds = data.Users.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        var productIds = data.Products.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var user in data.Users)
        {
            if (user.FarmCoins < 0 || user.FarmCoins > 1_000_000_000) errors.Add($"Баланс пользователя {user.Username} должен быть от 0 до 1 000 000 000 FC.");
            if (user.TotalCaseOpens < 0 || user.TotalUpgrades < 0 || user.TotalSales < 0)
                errors.Add($"Счётчики пользователя {user.Username} не могут быть отрицательными.");
            if (string.IsNullOrWhiteSpace(user.PasswordSalt) || string.IsNullOrWhiteSpace(user.PasswordHash))
                errors.Add($"У пользователя {user.Username} отсутствует хеш пароля.");
        }

        foreach (var product in data.Products)
        {
            if (string.IsNullOrWhiteSpace(product.Id) || string.IsNullOrWhiteSpace(product.Name)) errors.Add("В каталоге есть товар без ID или названия.");
            if (product.GameValue <= 0 || product.GameValue > 1_000_000m) errors.Add($"У товара {product.Name} игровая стоимость должна быть от 0,01 до 1 000 000.");
            if (product.Stock < 0 || product.Stock > 1_000_000) errors.Add($"У товара {product.Name} недопустимый остаток.");
        }

        foreach (var caseDefinition in data.Cases)
        {
            if (caseDefinition.Price <= 0 || caseDefinition.Price > 1_000_000) errors.Add($"Цена аптечки {caseDefinition.Name} должна быть от 1 до 1 000 000 FC.");
            if (caseDefinition.Rewards.Count == 0) errors.Add($"У аптечки {caseDefinition.Name} нет наград.");
            if (caseDefinition.Rewards.Any(r => r.Weight <= 0)) errors.Add($"У аптечки {caseDefinition.Name} есть неположительный вес.");
            if (caseDefinition.Rewards.Select(r => r.ProductId).Distinct(StringComparer.Ordinal).Count() != caseDefinition.Rewards.Count) errors.Add($"В аптечке {caseDefinition.Name} есть повторяющиеся предметы.");
            if (caseDefinition.Rewards.Sum(r => (long)r.Weight) != 10_000L) errors.Add($"Сумма весов аптечки {caseDefinition.Name} должна равняться 10000.");
            foreach (var reward in caseDefinition.Rewards)
            {
                if (!productIds.Contains(reward.ProductId)) errors.Add($"Аптечка {caseDefinition.Name} ссылается на отсутствующий предмет {reward.ProductId}.");
                else if (data.Products.First(p => p.Id == reward.ProductId).IsFictional == false) errors.Add($"Реальный лекарственный каталог не должен попадать в игровые дропы: {reward.ProductId}.");
            }
        }

        foreach (var item in data.Inventory)
        {
            if (!userIds.Contains(item.UserId)) errors.Add($"Инвентарь ссылается на неизвестного пользователя {item.UserId}.");
            if (!productIds.Contains(item.ProductId)) errors.Add($"Инвентарь ссылается на неизвестный предмет {item.ProductId}.");
            if (item.Quantity <= 0 || item.Quantity > 1_000_000) errors.Add($"В инвентаре есть недопустимое количество для {item.ProductId}.");
        }

        foreach (var reservation in data.Reservations)
        {
            if (!userIds.Contains(reservation.UserId)) errors.Add($"Резерв {reservation.Id} ссылается на неизвестного пользователя.");
            if (!productIds.Contains(reservation.ProductId)) errors.Add($"Резерв {reservation.Id} ссылается на неизвестный препарат.");
            if (reservation.Quantity <= 0) errors.Add($"Резерв {reservation.Id} имеет недопустимое количество.");
            if (reservation.ExpiresAtUtc <= reservation.CreatedAtUtc) errors.Add($"У резерва {reservation.Id} срок окончания не позже создания.");
        }

        return errors;
    }

    private static void CheckUnique(IEnumerable<string> values, string label, List<string> errors)
    {
        var list = values.ToList();
        if (list.Count != list.Distinct(StringComparer.Ordinal).Count()) errors.Add($"Найдены повторяющиеся значения: {label}.");
    }
}
