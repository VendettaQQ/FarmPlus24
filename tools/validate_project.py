#!/usr/bin/env python3
"""Static project checks for FarmPlus24; does not replace a Windows WPF build."""
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
errors = []
checks = []
case_reward_lists = []

def check(condition: bool, success: str, failure: str) -> None:
    if condition:
        checks.append(success)
    else:
        errors.append(failure)

# Project files and WPF markup.
csproj_path = ROOT / "src/FarmPlus24/FarmPlus24.csproj"
xaml_path = ROOT / "src/FarmPlus24/MainWindow.xaml"
app_xaml_path = ROOT / "src/FarmPlus24/App.xaml"
try:
    proj = ET.parse(csproj_path).getroot()
    props = {child.tag.split("}")[-1]: (child.text or "") for group in proj if group.tag.endswith("PropertyGroup") for child in group}
    check(props.get("TargetFramework") == "net10.0-windows", "Target framework .NET 10 Windows: OK", "Target framework is not net10.0-windows")
    check(props.get("UseWPF") == "true", "WPF enabled: OK", "UseWPF is not true")
    check(props.get("EnableWindowsTargeting") == "true", "Windows targeting enabled: OK", "EnableWindowsTargeting is not true")
    content_specs = " ".join((node.attrib.get("Include", "") + node.attrib.get("Link", "")) for group in proj if group.tag.endswith("ItemGroup") for node in group)
    check("assets\\**\\*.png" in content_specs, "User PNG assets are copied to the build output", "PNG assets are not copied to the build output")
    check(props.get("PublishSingleFile") == "true" and props.get("SelfContained") == "true" and props.get("RuntimeIdentifier") == "win-x64", "Project defaults to self-contained Windows x64 single-file publish", "Single-file publish properties are incomplete")
    check(props.get("IncludeNativeLibrariesForSelfExtract") == "true", "Native runtime libraries are bundled for self-extraction", "Native runtime libraries are not bundled")
    check(props.get("ApplicationIcon") == "Assets\\FarmPlus24.ico" and (csproj_path.parent / "Assets/FarmPlus24.ico").is_file(), "Executable icon file is configured and present", "Executable icon is missing or not configured")
    profile_path = csproj_path.parent / "Properties/PublishProfiles/win-x64.pubxml"
    profile_root = ET.parse(profile_path).getroot()
    profile_props = {child.tag.split("}")[-1]: (child.text or "") for child in profile_root.iter() if child is not profile_root}
    check(profile_props.get("PublishSingleFile") == "true" and profile_props.get("RuntimeIdentifier") == "win-x64" and profile_props.get("SelfContained") == "true", "Visual Studio win-x64 publish profile is self-contained and single-file", "Visual Studio publish profile is incomplete")
except Exception as exc:
    errors.append(f"Cannot parse csproj: {exc}")
for path in (xaml_path, app_xaml_path):
    try:
        ET.parse(path)
        checks.append(f"XML well-formed: {path.name}")
    except Exception as exc:
        errors.append(f"XAML parse failed ({path.name}): {exc}")
main_window = (ROOT / "src/FarmPlus24/MainWindow.xaml.cs").read_text(encoding="utf-8")
main_xaml = xaml_path.read_text(encoding="utf-8")
check('Icon="Assets/FarmPlus24.ico"' in main_xaml, "Main window uses the application icon", "Main window icon is not set")

# Catalog and case pools: IDs, probability sums and exclusive case membership.
seed = (ROOT / "src/FarmPlus24/Services/DataSeeder.cs").read_text(encoding="utf-8")
product_ids = re.findall(r'P\("([a-z0-9-]+)"', seed)
check(len(product_ids) >= 35, f"Catalog entries found: {len(product_ids)}", f"Catalog entry count too low: {len(product_ids)}")
art_map = (ROOT / "docs/art-assets.md").read_text(encoding="utf-8")
check(sum(1 for line in art_map.splitlines() if line.startswith("| ") and "assets/products/product-" in line) == len(product_ids), "Every catalog item has an exact image filename", "Catalog image filename map is incomplete")
check(len(product_ids) == len(set(product_ids)), "Catalog product IDs are unique", "Duplicate product IDs in seeder")
case_blocks = re.findall(r'new CaseDefinition\s*\{(.*?)\n\s*\}', seed, re.S)
check(len(case_blocks) == 4, f"Four case definitions found: {len(case_blocks)}", f"Expected 4 cases, found {len(case_blocks)}")
used_reward_ids = []
for index, block in enumerate(case_blocks, 1):
    name_match = re.search(r'Name\s*=\s*"([^"]+)"', block)
    price_match = re.search(r'Price\s*=\s*(\d+)', block)
    rewards_match = re.search(r'Rewards\s*=\s*\[(.*?)\]', block, re.S)
    if not rewards_match:
        errors.append(f"Case #{index} has no Rewards block")
        continue
    weights = [int(x) for x in re.findall(r'Weight\s*=\s*(\d+)', rewards_match.group(1))]
    ids = re.findall(r'ProductId\s*=\s*"([a-z0-9-]+)"', rewards_match.group(1))
    name = name_match.group(1) if name_match else f"Case #{index}"
    check(price_match is not None and int(price_match.group(1)) > 0, f"{name}: positive price", f"{name}: invalid price")
    check(len(ids) >= 5, f"{name}: at least five drops", f"{name}: fewer than five drops")
    check(len(weights) == len(ids) and sum(weights) == 10000 and all(w > 0 for w in weights), f"{name}: drop weights total 10000", f"{name}: invalid weights {weights} (sum={sum(weights)})")
    unknown = sorted(set(ids) - set(product_ids))
    check(not unknown, f"{name}: all drops point to catalog items", f"{name}: missing product IDs {unknown}")
    case_reward_lists.append(ids)
    used_reward_ids.extend(ids)
check(all(len(ids) == len(set(ids)) for ids in case_reward_lists), "No duplicate reward within a single case; cross-case reuse is allowed", "A case contains duplicate reward IDs")

# Core logic guards.
game = (ROOT / "src/FarmPlus24/Services/GameService.cs").read_text(encoding="utf-8")
store = (ROOT / "src/FarmPlus24/Services/AppStore.cs").read_text(encoding="utf-8")
checker = (ROOT / "src/FarmPlus24/Services/DataIntegrityChecker.cs").read_text(encoding="utf-8")
check("RandomNumberGenerator.GetInt32" in game, "Cryptographic random roll used for game outcomes", "Game roll is not using cryptographic RNG")
check("totalWeightLong != ExpectedWeightTotal" in game, "Runtime validates probability weight sum without integer overflow", "Runtime probability sum validation missing")
check("sourceValue >= target.GameValue" in game, "Upgrade requires target more valuable than stake", "Upgrade target-value guard missing")
check("CalculateUpgradeChanceBasisPoints(sourceValue, target.GameValue)" in game and "sourceValue / targetValue * UpgradeDifficultyFactor * 10_000m" in game and "chanceBasisPoints / 100d" in game and "GameService.CalculateUpgradeChanceBasisPoints(stake, targetProduct!.GameValue) / 100d" in main_window, "Upgrade wheel, displayed percentage and cryptographic roll share the 65% adjusted odds", "Upgrade chance display and random roll may differ")
check("checked(caseDefinition.Price * amount)" in game, "Case cost uses checked arithmetic", "Case cost overflow guard missing")
check("Rfc2898DeriveBytes.Pbkdf2" in (ROOT / "src/FarmPlus24/Services/PasswordService.cs").read_text(encoding="utf-8"), "PBKDF2 password hashing present", "PBKDF2 password hashing missing")
check("File.Move(temporary, _filePath, overwrite: true)" in store, "Atomic temp-file replace present", "Atomic file save step missing")
check("duplicate reward within a case" in checker.lower() or "duplicateids" in checker.lower() or "distinct" in checker.lower(), "Data integrity checker validates case reward uniqueness", "Case reward uniqueness check missing")
check("IsFictional == false" in checker, "Only fictional catalog objects may be configured as game drops", "Game-drop catalog safety validation missing")
check("target.IsFictional" in game and "!product.IsFictional" in game, "Upgrade blocks real catalog medicines", "Upgrade does not block real catalog medicines")
check("entries.Any(entry => _store.FindProduct(entry.ProductId) is not { IsFictional: true })" in game, "Sale blocks real catalog medicines", "Sale does not block real catalog medicines")
check("MaxInventoryStack - group.Count()" in game and "targetStack?.Quantity" in game, "Inventory stack caps are checked before reward/upgrade mutation", "Inventory stack capacity checks missing")
check("totalCoins > int.MaxValue" in game and "MaxFarmCoins - totalCoins" in game, "Sale overflow/maximum-balance guard is present", "Sale overflow guard is missing")
reservation = (ROOT / "src/FarmPlus24/Services/ReservationService.cs").read_text(encoding="utf-8")
check("TimeSpan.FromMinutes(minimumMinutes)" in reservation and "TimeSpan.FromMinutes(maximumMinutes)" in reservation and "ReservationMinMinutes" in reservation, "Custom reservation duration uses configurable bounded limits", "Reservation duration bounds missing")
check("p.IsFictional && p.GameValue > 0" in (ROOT / "src/FarmPlus24/MainWindow.xaml.cs").read_text(encoding="utf-8"), "Upgrade target picker contains fictional objects only", "Upgrade target picker contains non-game catalog objects")
check("Random.Shared.NextInt64(totalWeight)" in (ROOT / "src/FarmPlus24/MainWindow.xaml.cs").read_text(encoding="utf-8"), "Decorative live feed uses weighted case probabilities", "Decorative feed is not weighted by case probabilities")
check("for (int slot = _store.Data.Cases.Count + 1; slot <= 10; slot++)" in (ROOT / "src/FarmPlus24/MainWindow.xaml.cs").read_text(encoding="utf-8"), "Unconfigured case slots are rendered up to ten", "Future case placeholders are missing")
check("CreateArtOrPlaceholder" in main_window and "BitmapImage" in main_window, "Case/product PNGs load automatically with a safe fallback", "Art loader or fallback placeholder is missing")
check("const int frames = 180" in main_window and "await Task.Delay(32)" in main_window, "Case roulette has a slower ~5.8-second eased spin", "Case roulette timing is too short or missing")
check("Stretch = Stretch.None" in main_window and "Width = size" in main_window and "Height = size" in main_window, "Upgrade chance sector keeps its wheel-coordinate geometry", "Upgrade chance sector may be stretched or offset")

# Admin editor, image upload and new game presentation.
image_service = (ROOT / "src/FarmPlus24/Services/ImageAssetService.cs").read_text(encoding="utf-8")
models = (ROOT / "src/FarmPlus24/Models/Domain.cs").read_text(encoding="utf-8")
check("BuildAdminProductsTab" in main_window and "BuildAdminCategoriesTab" in main_window and "BuildAdminCasesTab" in main_window and "BuildAdminTextsTab" in main_window and "BuildAdminUsersTab" in main_window, "Admin has dedicated product/category/case/text/user editors", "Admin editor sections are incomplete")
check("OpenFileDialog" in main_window and "_imageAssets.Import" in main_window and "ImagesDirectory" in store and "File.Copy(sourcePath, destination" in image_service, "Admin image uploads are copied into persistent app-owned storage", "Image upload/persistence path is missing")
check("current.ImagePath = pendingImagePath" in main_window and "_store.Save();" in main_window[main_window.find('pendingImagePath = _imageAssets.Import(dialog.FileName, "products")'):main_window.find('pendingImagePath = _imageAssets.Import(dialog.FileName, "cases")')] and "BitmapDecoder.Create" in image_service and "pixelCount > 24_000_000L" in image_service, "Product image import immediately persists a validated picture", "Product image import is not validated or saved immediately")
case_upload = main_window[main_window.find('pendingImagePath = _imageAssets.Import(dialog.FileName, "cases")'):]
check("current.ImagePath = pendingImagePath" in case_upload and "_store.Save();" in case_upload, "Case cover import immediately persists the selected picture", "Case cover import is not saved immediately")
text_service = (ROOT / "src/FarmPlus24/Services/TextDocumentService.cs").read_text(encoding="utf-8")
check("GetManifestResourceStream" in text_service and 'EmbeddedResource Include="Content\\**\\*.txt"' in (ROOT / "src/FarmPlus24/FarmPlus24.csproj").read_text(encoding="utf-8"), "Built-in help documents are embedded for one-file deployment", "Help documents still depend on external files")
check("TextOverrides" in models and "_knownUiTexts" in main_window and "private string T(string text)" in main_window, "Interface text overrides are persistent and centrally applied", "Centralized editable text overrides are missing")
check("public string ImagePath" in models and "public bool IsVisible" in models and "public bool IsActive" in models, "Products and cases have image/visibility metadata", "Image and visibility metadata is missing")
check("AnimateCaseRouletteAsync" in main_window and "ScrollToHorizontalOffset" in main_window, "Case page has an animated horizontal roulette", "Animated case roulette missing")
check("BuildChanceWheel" in main_window and "RotateTransform.AngleProperty" in main_window, "Upgrader has a probability sector and rotating pointer", "Circular chance wheel/pointer missing")
# Regression checks for captured local state in the upgrader and generic T name shadowing.
upgrader_method = main_window.split("private void ShowUpgrader()", 1)[1].split("private Grid BuildChanceWheel", 1)[0]
callback_anchor = upgrader_method.find("toggle.Checked +=")
required_state = ["var sourceValueText =", "var wheelHost =", "RotateTransform pointerRotation =", "var multiplierText =", "var progress =", "var progressFrame =", "var upgradeButton =", "var targetToggles =", "var targetValueText ="]
state_positions = [upgrader_method.find(item) for item in required_state]
check(callback_anchor > 0 and all(pos >= 0 and pos < callback_anchor for pos in state_positions), "Upgrader captured UI state is initialized before event callbacks", "Upgrader event callbacks capture locals before initialization")
check("CreateDataGrid<TRow>(IEnumerable<TRow>" in main_window and "CreateDataGrid<T>(IEnumerable<T>" not in main_window, "Generic data-grid type parameter does not shadow the text helper T()", "Generic data-grid type parameter shadows the T() text helper")
check("Поиск по текстам интерфейса" in main_window and "row.Key.Contains(term" in main_window, "Admin text editor includes a filter", "Admin text editor search/filter is missing")
check("double startOffset = Math.Max(720, ActualHeight);" in main_window, "Game panel slide-in covers the full window height", "Game panel slide-in offset is not responsive")
check("rewardCards" in main_window and "ШАНС {reward.Weight / 100d:F2}%" in main_window, "Case contents are shown as reward cards with visible odds", "Case reward cards/odds are missing")
check("DefaultCaseImagePath" in main_window and "case-booster.png" in main_window, "Seed case image fallback paths match the asset guide", "Case image fallback paths are missing")
check("IsPathInside" in main_window and "insideUploadedAssets" in main_window, "Image loader is restricted to app assets and app-owned uploads", "Image loader path restriction is missing")
check("ConfigureComboBoxPalette(amountPicker, dark: true)" in main_window and main_window.count("ConfigureComboBoxPalette(") >= 6, "Case multiplier and admin combo boxes have coordinated readable palettes", "ComboBox contrast palette is missing")
check("TextBlock.ForegroundProperty" in main_window and "ElementStyle = cellTextStyle" in main_window and "DataGridRow.IsSelectedProperty" in main_window, "DataGrid inventory/admin cells have explicit readable text and selection colors", "DataGrid text contrast styles are missing")
check("checked(value * 5m)" in seed and all(f"Price = {v}" in seed for v in ("600", "900", "1320", "1800")), "Catalog and case in-game prices are raised", "In-game prices were not raised")
check("public int StartingBalance { get; set; } = 2_000" in models and "public int FarmCoins { get; set; } = 2_000" in models, "New accounts receive 2,000 FC by default", "Starting balance is not updated")
check('valueBox.Text = "500"' in main_window and 'GameValue = current?.GameValue ?? 500' in main_window, "New admin-created catalog items start with a higher default value", "New catalog item default value was not raised")
check("Data.SchemaVersion < 3" in store and "product.GameValue * 5m" in store and "caseDefinition.Price * 6L" in store, "Existing local save migrates once to the revised economy", "Existing save migration is missing")
check(store.find("Normalize potentially missing legacy text fields") < store.find("if (Data.SchemaVersion < 3)"), "Legacy text fields are normalized before content migration", "Legacy migration may inspect null text fields")
check("ТВОЯ СТАВКА" in main_window and "Инвентарь" in main_window and "#263B31" in main_window, "Inventory and upgrader use high-contrast readable text", "Inventory contrast palette is missing")
check("Демонстрационное" not in main_window and "вымышленный" not in main_window.lower() and "фантазированно" not in main_window.lower(), "Customer-facing window code avoids unwanted meta labels", "Customer-facing window still contains unwanted meta labels")
normal_shell = main_window.split("private void BuildShell()", 1)[1].split("private ControlTemplate CreateRoundButtonTemplate", 1)[0]
check("_balanceText = null;" in normal_shell and "if (_gameMode)" in normal_shell and "Grid.SetColumn(identity, _gameMode ? 2 : 1)" in normal_shell, "Coin balance is hidden on the ordinary pharmacy screen", "Coin balance is still displayed on the ordinary pharmacy screen")
help_text = (ROOT / "src/FarmPlus24/Content/terminal-help.txt").read_text(encoding="utf-8").lower()
safe_text = (ROOT / "src/FarmPlus24/Content/safe-catalog-rules.txt").read_text(encoding="utf-8").lower()
check(not any(word in help_text for word in ("коллекц", "игров", "кейс", "апгрейд", "фарм коин", "тестовые аккаунты")), "F1 help stays within the pharmacy workflow", "F1 help reveals the hidden collection/economy or staff credentials")
check(not any(word in safe_text for word in ("игровая стоимость", "шанс выпадения", "апгрейдер", "фарм коин")), "Catalog guidance does not reveal the hidden collection economy", "Catalog guidance reveals game mechanics in pharmacy mode")
check("using Ellipse = System.Windows.Shapes.Ellipse;" in main_window and "System.Windows.Shapes.Path" in main_window, "WPF Ellipse is explicitly aliased without conflicting with System.IO.Path", "WPF Ellipse alias/path namespace conflict guard is missing")
settings_model = (ROOT / "src/FarmPlus24/Models/Domain.cs").read_text(encoding="utf-8")
check("BuildAdminSettingsTab" in main_window and "Tag = \"settings\"" in main_window, "Admin has persistent global settings editor", "Admin global settings editor is missing")
check("SalePercent" in game and "_store.Data.Settings.SalePercent" in game, "Sale percentage setting drives the economy service", "Sale percentage is not connected to game logic")
check("ReservationMinMinutes" in reservation and "ReservationMaxMinutes" in reservation, "Reservation boundaries are configurable in the reservation service", "Reservation settings are not connected to the service")
check("public sealed class AppSettings" in settings_model and "public AppSettings Settings" in settings_model, "Settings are part of persistent JSON model", "Persistent application settings model is missing")

check("private void SwitchMode()" in main_window and "Content = _gameMode ?" in main_window, "Game mode is switched from the lower floating arrow", "Bottom mode arrow missing")
check("Создать аккаунт" in main_window and "PasswordService.CreateHash(password.Password)" in main_window, "Admin can create accounts with hashed passwords", "Admin account creation is missing")
check("TextDocumentService.Load(\"Content/terminal-help.txt\")" in main_window and "key.Length > 10000" in main_window, "Long built-in help/catalog documents can be edited in the text editor", "Long UI document editing support is missing")

# Documentation requirements.
usecase = (ROOT / "docs/use-case.puml").read_text(encoding="utf-8")
classdiag = (ROOT / "docs/class-diagram.puml").read_text(encoding="utf-8")
requirements = (ROOT / "docs/requirements-matrix.md").read_text(encoding="utf-8")
check("настроек экономики/резервов" in requirements and "Tag = \"settings\"" in main_window, "Admin settings documented in requirements matrix", "Admin settings are missing from the requirements matrix")
check("settings: AppSettings" in classdiag, "Persistent settings represented in class diagram", "AppSettings relationship missing from class diagram")
check(len(re.findall(r'^\s*usecase\s', usecase, re.M)) >= 8 and len(re.findall(r'^\s*usecase\s', usecase, re.M)) <= 12, f"Use Case count within 8–12 ({len(re.findall(r'^\s*usecase\s', usecase, re.M))})", "Use Case count outside 8–12")
check(all(x in usecase for x in ('actor "Покупатель"', 'actor "Фармацевт"', 'actor "Администратор"')), "Three required actors documented", "Required actors missing from Use Case")
check("<<include>>" in usecase and "<<extend>>" in usecase, "Use Case includes include and extend", "Use Case include/extend relationship missing")
check(len(re.findall(r'^class\s', classdiag, re.M)) >= 6 and len(re.findall(r'^class\s', classdiag, re.M)) <= 10, "Class diagram count within 6–10", "Class diagram count outside 6–10")
for relative in ["README.md", "docs/workflow.md", "docs/requirements-matrix.md", "docs/test-checklist.md", "docs/case-art-naming.md", "docs/art-assets.md", "docs/git-publishing.md", "src/FarmPlus24/Content/terminal-help.txt", "src/FarmPlus24/Content/safe-catalog-rules.txt"]:
    check((ROOT / relative).is_file(), f"Required document exists: {relative}", f"Missing document: {relative}")
for relative in ["docs/diagrams/use-case.png", "docs/diagrams/class-diagram.png"]:
    path = ROOT / relative
    check(path.is_file() and path.stat().st_size > 10000, f"Rendered diagram exists: {relative}", f"Missing or too-small diagram: {relative}")

# Delimiter-balance sanity check. Ignore comments, character literals and complete string literals.
def strip_comments_and_literals(src: str) -> str:
    out = []
    i = 0
    n = len(src)
    while i < n:
        if src.startswith("//", i):
            end = src.find("\n", i)
            if end < 0: break
            out.append("\n")
            i = end + 1
        elif src.startswith("/*", i):
            end = src.find("*/", i + 2)
            if end < 0: break
            out.extend("\n" for c in src[i:end+2] if c == "\n")
            i = end + 2
        elif src[i] in ('"', "'") or (src[i] == '$' and i + 1 < n and src[i+1] == '"'):
            if src[i] == '$': i += 1
            quote = src[i]
            i += 1
            while i < n:
                if src[i] == "\\":
                    i += 2
                elif src[i] == quote:
                    i += 1
                    break
                else:
                    i += 1
            out.append(" ")
        else:
            out.append(src[i])
            i += 1
    return "".join(out)

for path in sorted((ROOT / "src/FarmPlus24").rglob("*.cs")):
    code = strip_comments_and_literals(path.read_text(encoding="utf-8"))
    stack = []
    pairs = {')': '(', ']': '[', '}': '{'}
    bad = None
    for pos, char in enumerate(code):
        if char in "([{": stack.append((char, pos))
        elif char in ")]}":
            if not stack or stack[-1][0] != pairs[char]:
                bad = (pos, char)
                break
            stack.pop()
    detail = bad if bad is not None else (stack[-1] if stack else "unknown")
    check(bad is None and not stack, f"C# delimiter balance: {path.name}", f"C# delimiter mismatch: {path.name} ({detail})")

print(f"Static checks passed: {len(checks)}")
for item in checks:
    print("[OK]", item)
if errors:
    print(f"\nStatic checks failed: {len(errors)}")
    for item in errors:
        print("[FAIL]", item)
    sys.exit(1)
print("\nNo static validation errors found. A Windows WPF compile is still required.")
