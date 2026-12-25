using System.Security.Cryptography;
using FarmPlus24.Models;

namespace FarmPlus24.Services;

public sealed class GameService
{
    private readonly AppStore _store;
    private const int ExpectedWeightTotal = 10_000;
    private const int MaxInventoryStack = 1_000_000;
    private const int MaxFarmCoins = 1_000_000_000;
    private const decimal UpgradeDifficultyFactor = 0.65m;

    public GameService(AppStore store) => _store = store;

    public (bool Success, string Message) ClaimRewardImageView(string userId)
    {
        var user = _store.FindUser(userId);
        if (user is null) return (false, "Аккаунт не найден.");
        if (user.FarmCoins >= 1_000) return (false, "Бонус доступен только при балансе меньше 1 000 FC.");
        if (user.RewardImageViewsUsed >= 3) return (false, "Лимит просмотров на этом аккаунте исчерпан.");
        if (user.FarmCoins > 1_000_000_000 - 1_000) return (false, "Достигнут максимальный баланс.");
        user.FarmCoins += 1_000;
        user.RewardImageViewsUsed++;
        _store.Save();
        return (true, "Начислено 1 000 FC.");
    }

    public (bool Success, string Message, CaseOpenResult? Result) OpenCase(string userId, string caseId, int amount)
    {
        if (amount is not (1 or 2 or 5 or 10))
            return (false, "Можно открыть только 1, 2, 5 или 10 кейсов за раз.", null);

        var user = _store.FindUser(userId);
        var caseDefinition = _store.FindCase(caseId);
        if (user is null || caseDefinition is null)
            return (false, "Пользователь или аптечка не найдены.", null);
        if (!caseDefinition.IsActive)
            return (false, "Эта аптечка сейчас отключена администратором.", null);
        if (caseDefinition.Price <= 0)
            return (false, "У аптечки некорректная цена.", null);
        if (caseDefinition.Rewards.Count == 0 || caseDefinition.Rewards.Any(r =>
                r.Weight <= 0 || _store.FindProduct(r.ProductId) is not { IsFictional: true }))
            return (false, "В пуле наград аптечки есть некорректные записи. Допускаются только коллекционные позиции.", null);

        long totalWeightLong = caseDefinition.Rewards.Sum(r => (long)r.Weight);
        if (totalWeightLong != ExpectedWeightTotal)
            return (false, $"Ошибка настройки вероятностей: сумма весов должна быть {ExpectedWeightTotal}, сейчас {totalWeightLong}.", null);
        int totalWeight = (int)totalWeightLong;

        int totalCost;
        try { totalCost = checked(caseDefinition.Price * amount); }
        catch (OverflowException) { return (false, "Слишком большая сумма открытия.", null); }
        if (user.FarmCoins < totalCost)
            return (false, $"Недостаточно Фарма Коинов. Нужно {totalCost}, доступно {user.FarmCoins}.", null);

        var drops = new List<DropResult>(amount);
        for (int i = 0; i < amount; i++)
        {
            int roll = RandomNumberGenerator.GetInt32(totalWeight);
            int cumulative = 0;
            CaseReward chosen = caseDefinition.Rewards[^1];
            foreach (var reward in caseDefinition.Rewards)
            {
                cumulative += reward.Weight;
                if (roll < cumulative)
                {
                    chosen = reward;
                    break;
                }
            }
            var product = _store.FindProduct(chosen.ProductId)!;
            drops.Add(new DropResult(product.Id, product.Name, product.Rarity, product.GameValue));
        }

        foreach (var group in drops.GroupBy(d => d.ProductId, StringComparer.Ordinal))
        {
            int currentQuantity = _store.Data.Inventory.FirstOrDefault(i => i.UserId == userId && i.ProductId == group.Key)?.Quantity ?? 0;
            if (currentQuantity > MaxInventoryStack - group.Count())
                return (false, "В инвентаре закончено место для одного из выпавших предметов.", null);
        }

        int previousOpens = user.TotalCaseOpens;
        int nextOpenCount;
        try { nextOpenCount = checked(previousOpens + amount); }
        catch (OverflowException) { return (false, "Счётчик открытий достиг предельного значения.", null); }

        user.FarmCoins -= totalCost;
        user.TotalCaseOpens = nextOpenCount;
        foreach (var drop in drops) AddInventoryItem(userId, drop.ProductId, 1);
        int awarded = ClaimCaseAchievements(user, previousOpens, user.TotalCaseOpens);
        _store.Save();

        return (true, "Аптечка успешно открыта.", new CaseOpenResult(caseDefinition.Name, amount, totalCost, awarded, drops));
    }

    public (bool Success, string Message, UpgradeResult? Result) TryUpgrade(string userId, IEnumerable<string> selectedProductIds, string targetProductId)
    {
        var user = _store.FindUser(userId);
        var target = _store.FindProduct(targetProductId);
        if (user is null || target is null)
            return (false, "Не удалось найти пользователя или целевой предмет.", null);
        if (!target.IsFictional)
            return (false, "В апгрейдере можно использовать только коллекционные позиции.", null);

        var ids = selectedProductIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return (false, "Выбери хотя бы один предмет из инвентаря.", null);
        if (ids.Contains(targetProductId, StringComparer.Ordinal))
            return (false, "Нельзя использовать целевой предмет как собственную ставку.", null);

        var selected = new List<(InventoryItem Item, Product Product)>();
        foreach (string id in ids)
        {
            var item = _store.Data.Inventory.FirstOrDefault(x => x.UserId == userId && x.ProductId == id && x.Quantity > 0);
            var product = _store.FindProduct(id);
            if (item is null || product is null) return (false, "Инвентарь изменился. Обнови список и попробуй снова.", null);
            if (!product.IsFictional) return (false, "В апгрейдере нельзя использовать реальные препараты каталога.", null);
            selected.Add((item, product));
        }

        decimal sourceValue = selected.Sum(x => x.Product.GameValue);
        if (sourceValue <= 0 || target.GameValue <= 0)
            return (false, "У предметов должна быть положительная игровая стоимость.", null);
        if (sourceValue >= target.GameValue)
            return (false, "Для апгрейда суммарная стоимость ставки должна быть ниже стоимости желаемого предмета.", null);

        var targetStack = _store.Data.Inventory.FirstOrDefault(i => i.UserId == userId && i.ProductId == targetProductId);
        if ((targetStack?.Quantity ?? 0) >= MaxInventoryStack)
            return (false, "В инвентаре закончено место для целевого предмета.", null);
        int nextUpgradeCount;
        try { nextUpgradeCount = checked(user.TotalUpgrades + 1); }
        catch (OverflowException) { return (false, "Счётчик апгрейдов достиг предельного значения.", null); }

        int chanceBasisPoints = CalculateUpgradeChanceBasisPoints(sourceValue, target.GameValue);
        double chance = chanceBasisPoints / 100d;
        bool success = RandomNumberGenerator.GetInt32(10_000) < chanceBasisPoints;

        foreach (var pair in selected)
        {
            pair.Item.Quantity--;
            if (pair.Item.Quantity <= 0) _store.Data.Inventory.Remove(pair.Item);
        }

        if (success) AddInventoryItem(userId, targetProductId, 1);
        user.TotalUpgrades = nextUpgradeCount;
        bool firstUpgrade = !_store.Data.AchievementClaims.Any(a => a.UserId == userId && a.AchievementId == "first-upgrade");
        int coinsAwarded = firstUpgrade ? ClaimAchievement(user, "first-upgrade", _store.Data.Settings.FirstUpgradeBonus) : 0;
        _store.Save();

        string message = success
            ? $"УСПЕХ! Получен предмет «{target.Name}»."
            : "Неудача. Предметы, поставленные на апгрейд, потеряны.";
        return (true, message, new UpgradeResult(success, chance, sourceValue, target.GameValue, target.Name, message));
    }

    public static int CalculateUpgradeChanceBasisPoints(decimal sourceValue, decimal targetValue)
    {
        if (sourceValue <= 0m || targetValue <= sourceValue) return 0;
        decimal adjusted = decimal.Floor(sourceValue / targetValue * UpgradeDifficultyFactor * 10_000m);
        return Math.Clamp((int)adjusted, 1, 9_999);
    }

    public (bool Success, string Message, int CoinsReceived) SellAllOfSelected(string userId, IEnumerable<string> selectedProductIds)
    {
        var user = _store.FindUser(userId);
        if (user is null) return (false, "Пользователь не найден.", 0);
        var ids = selectedProductIds.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0) return (false, "Выбери предметы для продажи.", 0);

        var entries = _store.Data.Inventory.Where(i => i.UserId == userId && ids.Contains(i.ProductId) && i.Quantity > 0).ToList();
        if (entries.Count == 0) return (false, "Выбранные предметы уже отсутствуют в инвентаре.", 0);
        if (entries.Any(entry => _store.FindProduct(entry.ProductId) is not { IsFictional: true }))
            return (false, "Продавать через игровую систему можно только коллекционные позиции.", 0);

        long totalCoins;
        int nextSalesCount;
        try
        {
            totalCoins = entries.Sum(entry =>
            {
                var product = _store.FindProduct(entry.ProductId)!;
                long unitPrice = Math.Max(1L, (long)Math.Floor(product.GameValue * _store.Data.Settings.SalePercent / 100m));
                return checked(unitPrice * entry.Quantity);
            });
            nextSalesCount = checked(user.TotalSales + 1);
        }
        catch (OverflowException)
        {
            return (false, "Сумма продажи или счётчик достигли предельного значения. Операция отменена.", 0);
        }

        if (totalCoins <= 0 || totalCoins > int.MaxValue || user.FarmCoins > MaxFarmCoins - totalCoins)
            return (false, "Баланс достиг лимита или сумма продажи слишком велика. Предметы не списаны.", 0);
        int coins = (int)totalCoins;
        foreach (var entry in entries) _store.Data.Inventory.Remove(entry);

        user.FarmCoins += coins;
        user.TotalSales = nextSalesCount;
        bool firstSale = !_store.Data.AchievementClaims.Any(a => a.UserId == userId && a.AchievementId == "first-sale");
        if (firstSale) ClaimAchievement(user, "first-sale", _store.Data.Settings.FirstSaleBonus);
        _store.Save();
        return (true, $"Предметы проданы. Начислено {coins} Фарма Коинов.", coins);
    }

    public List<InventoryRow> GetInventory(string userId) => _store.Data.Inventory
        .Where(i => i.UserId == userId && i.Quantity > 0)
        .Select(i => (Item: i, Product: _store.FindProduct(i.ProductId)))
        .Where(x => x.Product is not null)
        .Select(x => new InventoryRow(x.Product!.Id, x.Product.Name, x.Item.Quantity, x.Product.GameValue, x.Product.Rarity.ToString()))
        .OrderByDescending(x => x.GameValue)
        .ToList();

    private int ClaimCaseAchievements(UserAccount user, int before, int after)
    {
        int total = 0;
        if (before < 1 && after >= 1) total += ClaimAchievement(user, "first-case", _store.Data.Settings.FirstCaseBonus);
        if (before < 5 && after >= 5) total += ClaimAchievement(user, "five-cases", _store.Data.Settings.FiveCasesBonus);
        if (before < 10 && after >= 10) total += ClaimAchievement(user, "ten-cases", _store.Data.Settings.TenCasesBonus);
        return total;
    }

    private int ClaimAchievement(UserAccount user, string id, int reward)
    {
        if (_store.Data.AchievementClaims.Any(a => a.UserId == user.Id && a.AchievementId == id)) return 0;
        if (reward < 0 || user.FarmCoins > MaxFarmCoins - reward) return 0;
        _store.Data.AchievementClaims.Add(new AchievementClaim { UserId = user.Id, AchievementId = id });
        user.FarmCoins += reward;
        return reward;
    }

    private void AddInventoryItem(string userId, string productId, int quantity)
    {
        var existing = _store.Data.Inventory.FirstOrDefault(i => i.UserId == userId && i.ProductId == productId);
        if (existing is null)
            _store.Data.Inventory.Add(new InventoryItem { UserId = userId, ProductId = productId, Quantity = quantity });
        else
            existing.Quantity = checked(existing.Quantity + quantity);
    }
}
