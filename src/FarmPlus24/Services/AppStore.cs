using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using FarmPlus24.Models;

namespace FarmPlus24.Services;

public sealed class AppStore
{
    private readonly object _sync = new();
    private readonly string _directory;
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public StoreData Data { get; private set; } = new();
    public string DataFilePath => _filePath;
    public string DataDirectory => _directory;
    public string ImagesDirectory => Path.Combine(_directory, "images");

    public AppStore()
    {
        _directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FarmPlus24");
        _filePath = Path.Combine(_directory, "farmplus-data.json");
    }

    public void Load()
    {
        lock (_sync)
        {
            Directory.CreateDirectory(_directory);
            if (File.Exists(_filePath))
            {
                try
                {
                    string json = File.ReadAllText(_filePath);
                    Data = JsonSerializer.Deserialize<StoreData>(json, _jsonOptions) ?? new StoreData();
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                    string backup = _filePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                    try { File.Copy(_filePath, backup, overwrite: false); } catch { /* сохранение резервной копии не должно мешать запуску */ }
                    Data = new StoreData();
                }
            }
            else
            {
                // Первый запуск: импортируем подготовленные администратором данные,
                // вложенные в проект. После копирования рабочей становится копия
                // в %LOCALAPPDATA%\\FarmPlus24; исходный файл проекта не изменяется.
                string projectDataPath = Path.Combine(
                    AppContext.BaseDirectory, "assets", "data", "farmplus-data.json");

                if (File.Exists(projectDataPath))
                {
                    try
                    {
                        File.Copy(projectDataPath, _filePath, overwrite: false);
                        string json = File.ReadAllText(_filePath);
                        Data = JsonSerializer.Deserialize<StoreData>(json, _jsonOptions) ?? new StoreData();
                    }
                    catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                    {
                        Data = new StoreData();
                    }
                }
                else
                {
                    Data = new StoreData();
                }
            }

            Data.Settings ??= new AppSettings();
            if (Data.SchemaVersion < 1) Data.SchemaVersion = 1;
            Data.Users ??= [];
            Data.Products ??= [];
            Data.Cases ??= [];
            Data.Inventory ??= [];
            Data.Reservations ??= [];
            Data.AchievementClaims ??= [];
            Data.Categories ??= [];
            Data.TextOverrides ??= new Dictionary<string, string>(StringComparer.Ordinal);

            // Normalize potentially missing legacy text fields before inspecting them during migration.
            foreach (var product in Data.Products)
            {
                product.SearchTags ??= [];
                product.ImagePath ??= "";
                product.Category ??= "";
                product.Description ??= "";
                product.Instruction ??= "";
            }
            foreach (var caseDefinition in Data.Cases)
            {
                caseDefinition.Rewards ??= [];
                caseDefinition.ImagePath ??= "";
                caseDefinition.Accent ??= "#8A6CFF";
                caseDefinition.Description ??= "";
            }
            Data.Categories = Data.Categories.Where(category => !string.IsNullOrWhiteSpace(category)).ToList();

            // One-time economy/content migration for installations created by earlier project builds.
            if (Data.SchemaVersion < 3)
            {
                var refreshed = DataSeeder.CreateProducts().ToDictionary(p => p.Id, StringComparer.Ordinal);
                foreach (var product in Data.Products)
                {
                    product.GameValue = Math.Clamp(product.GameValue * 5m, 1m, 1_000_000_000m);
                    if (refreshed.TryGetValue(product.Id, out var updated))
                    {
                        if (product.Category.Contains("демонстрац", StringComparison.OrdinalIgnoreCase) ||
                            product.Category.Contains("вымышлен", StringComparison.OrdinalIgnoreCase) ||
                            product.Category.Equals("Игровой объект", StringComparison.OrdinalIgnoreCase))
                            product.Category = updated.Category;
                        if (product.Description.Contains("демонстрац", StringComparison.OrdinalIgnoreCase) ||
                            product.Description.Contains("вымышлен", StringComparison.OrdinalIgnoreCase) ||
                            product.Description.Contains("фантаст", StringComparison.OrdinalIgnoreCase) ||
                            product.Description.Contains("шуточ", StringComparison.OrdinalIgnoreCase))
                            product.Description = updated.Description;
                        if (product.Instruction.Contains("демонстрац", StringComparison.OrdinalIgnoreCase) ||
                            product.Instruction.Contains("вымышлен", StringComparison.OrdinalIgnoreCase))
                            product.Instruction = updated.Instruction;
                    }
                }
                foreach (var caseDefinition in Data.Cases)
                    caseDefinition.Price = (int)Math.Clamp((long)caseDefinition.Price * 6L, 1L, 1_000_000L);
                Data.Categories = Data.Categories.Where(category =>
                    !string.IsNullOrWhiteSpace(category) &&
                    !category.Contains("демонстрац", StringComparison.OrdinalIgnoreCase) &&
                    !category.Contains("вымышлен", StringComparison.OrdinalIgnoreCase) &&
                    !category.Equals("Игровой объект", StringComparison.OrdinalIgnoreCase)).ToList();
                if (Data.Settings.StartingBalance == 700) Data.Settings.StartingBalance = 2_000;
                Data.SchemaVersion = 3;
            }

            if (Data.Products.Count == 0) Data.Products = DataSeeder.CreateProducts();
            if (Data.Cases.Count == 0) Data.Cases = DataSeeder.CreateCases();
            foreach (string category in Data.Products.Select(p => p.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase))
                if (!Data.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)) Data.Categories.Add(category);
            Directory.CreateDirectory(ImagesDirectory);
            EnsureBuiltInAccount("admin", "Главный администратор", UserRole.Administrator, 2500);
            EnsureBuiltInAccount("pharmacist", "Фармацевт", UserRole.Pharmacist, 500);
            ExpireReservations();
            SaveUnsafe();
        }
    }

    private void EnsureBuiltInAccount(string username, string displayName, UserRole role, int coins)
    {
        if (Data.Users.Any(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase))) return;
        var hash = PasswordService.CreateHash("PharmPlus24!");
        Data.Users.Add(new UserAccount
        {
            Username = username,
            DisplayName = displayName,
            Role = role,
            FarmCoins = coins,
            PasswordSalt = hash.Salt,
            PasswordHash = hash.Hash
        });
    }

    public UserAccount? Authenticate(string username, string password)
    {
        lock (_sync)
        {
            var user = Data.Users.FirstOrDefault(u => string.Equals(u.Username, username.Trim(), StringComparison.OrdinalIgnoreCase));
            return user is not null && PasswordService.Verify(password, user.PasswordSalt, user.PasswordHash) ? user : null;
        }
    }

    public (bool Success, string Message, UserAccount? User) Register(string username, string displayName, string password)
    {
        username = username.Trim();
        displayName = displayName.Trim();
        if (username.Length is < 3 or > 20 || username.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-')))
            return (false, "Логин: от 3 до 20 букв/цифр, дефис или подчёркивание.", null);
        if (displayName.Length is < 2 or > 40)
            return (false, "Укажи отображаемое имя от 2 до 40 символов.", null);
        if (password.Length < 8)
            return (false, "Пароль должен содержать не менее 8 символов.", null);

        lock (_sync)
        {
            if (Data.Users.Any(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)))
                return (false, "Такой логин уже занят.", null);

            var hash = PasswordService.CreateHash(password);
            var user = new UserAccount
            {
                Username = username,
                DisplayName = displayName,
                Role = UserRole.Customer,
                PasswordSalt = hash.Salt,
                PasswordHash = hash.Hash,
                FarmCoins = Math.Clamp(Data.Settings.StartingBalance, 0, 1_000_000_000)
            };
            Data.Users.Add(user);
            SaveUnsafe();
            return (true, $"Аккаунт создан. Начислен стартовый баланс {user.FarmCoins:N0} Фарма Коинов.", user);
        }
    }

    public void Save()
    {
        lock (_sync) SaveUnsafe();
    }

    private void SaveUnsafe()
    {
        Directory.CreateDirectory(_directory);
        string temporary = _filePath + ".tmp";
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(Data, _jsonOptions);
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, _filePath, overwrite: true);
    }

    public void ExpireReservations()
    {
        bool changed = false;
        foreach (var reservation in Data.Reservations.Where(r => r.Status == "Активна" && r.ExpiresAtUtc <= DateTime.UtcNow))
        {
            reservation.Status = "Истекла";
            changed = true;
        }
        if (changed) SaveUnsafe();
    }

    public UserAccount? FindUser(string id) => Data.Users.FirstOrDefault(u => u.Id == id);
    public Product? FindProduct(string id) => Data.Products.FirstOrDefault(p => p.Id == id);
    public CaseDefinition? FindCase(string id) => Data.Cases.FirstOrDefault(c => c.Id == id);
}
