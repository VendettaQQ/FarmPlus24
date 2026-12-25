namespace FarmPlus24.Models;

public enum UserRole
{
    Customer,
    Pharmacist,
    Administrator
}

public enum Rarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

public sealed class UserAccount
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Customer;
    public string PasswordSalt { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public int FarmCoins { get; set; } = 2_000;
    public int TotalCaseOpens { get; set; }
    public int TotalUpgrades { get; set; }
    public int TotalSales { get; set; }
    public int RewardImageViewsUsed { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Product
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public string Instruction { get; set; } = "";
    public decimal GameValue { get; set; }
    public int Stock { get; set; } = 10;
    public Rarity Rarity { get; set; } = Rarity.Common;
    public bool IsFictional { get; set; }
    public bool IsVisible { get; set; } = true;
    public List<string> SearchTags { get; set; } = [];
    public string ImagePath { get; set; } = "";
}

public sealed class InventoryItem
{
    public string UserId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public int Quantity { get; set; }
    public DateTime AcquiredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CaseReward
{
    public string ProductId { get; set; } = "";
    public int Weight { get; set; }
}

public sealed class CaseDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Accent { get; set; } = "#8A6CFF";
    public int Price { get; set; }
    public string ImagePath { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<CaseReward> Rewards { get; set; } = [];
}

public sealed class Reservation
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public string Status { get; set; } = "Активна";
}

public sealed class AchievementClaim
{
    public string UserId { get; set; } = "";
    public string AchievementId { get; set; } = "";
    public DateTime ClaimedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AppSettings
{
    public int StartingBalance { get; set; } = 2_000;
    public decimal SalePercent { get; set; } = 35m;
    public int ReservationMinMinutes { get; set; } = 1;
    public int ReservationMaxMinutes { get; set; } = 10_080;
    public int FirstCaseBonus { get; set; } = 50;
    public int FiveCasesBonus { get; set; } = 100;
    public int TenCasesBonus { get; set; } = 200;
    public int FirstUpgradeBonus { get; set; } = 40;
    public int FirstSaleBonus { get; set; } = 25;
}

public sealed class StoreData
{
    public int SchemaVersion { get; set; } = 3;
    public AppSettings Settings { get; set; } = new();
    public List<UserAccount> Users { get; set; } = [];
    public List<Product> Products { get; set; } = [];
    public List<CaseDefinition> Cases { get; set; } = [];
    public List<InventoryItem> Inventory { get; set; } = [];
    public List<Reservation> Reservations { get; set; } = [];
    public List<AchievementClaim> AchievementClaims { get; set; } = [];
    public List<string> Categories { get; set; } = [];
    public Dictionary<string, string> TextOverrides { get; set; } = new(StringComparer.Ordinal);
}

public sealed record InventoryRow(string ProductId, string Name, int Quantity, decimal GameValue, string Rarity);
public sealed record CaseOpenResult(string CaseName, int OpenedCount, int CoinsSpent, int CoinsAwarded, List<DropResult> Drops);
public sealed record DropResult(string ProductId, string ProductName, Rarity Rarity, decimal GameValue);
public sealed record UpgradeResult(bool Success, double ChancePercent, decimal SourceValue, decimal TargetValue, string TargetName, string Message);
