using System.Globalization;
using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ellipse = System.Windows.Shapes.Ellipse;
using FarmPlus24.Models;
using FarmPlus24.Services;

namespace FarmPlus24;

public partial class MainWindow : Window
{
    private readonly AppStore _store = new();
    private GameService _game = null!;
    private ReservationService _reservations = null!;
    private ImageAssetService _imageAssets = null!;
    private UserAccount? _currentUser;
    private bool _registerMode;
    private bool _gameMode;
    private string? _selectedCaseId;
    private string _adminTab = "products";
    private readonly HashSet<string> _knownUiTexts = new(StringComparer.Ordinal);
    private string _activePage = "catalog";
    private Grid? _contentHost;
    private TextBlock? _balanceText;
    private Button? _rewardImageButton;
    private TextBox? _loginUserBox;
    private PasswordBox? _loginPasswordBox;
    private TextBox? _catalogSearchBox;
    private DispatcherTimer? _feedTimer;
    private DispatcherTimer? _gamePromoTimer;
    private StackPanel? _feedItems;
    private readonly string[] _fakeNames = ["MedFox", "Капсула_77", "Guest_042", "ЛунныйЁж", "PharmCat", "PixelBear", "Сталкер_13", "НочнойКурьер", "ДокторПиксель"];

    public MainWindow()
    {
        InitializeComponent();
        _store.Load();
        var integrityIssues = DataIntegrityChecker.Validate(_store.Data);
        if (integrityIssues.Count > 0)
            MessageBox.Show(this, T("Проверка данных обнаружила проблемы:\n- " + string.Join("\n- ", integrityIssues)), T("Проверка целостности"), MessageBoxButton.OK, MessageBoxImage.Warning);
        _game = new GameService(_store);
        _reservations = new ReservationService(_store);
        _imageAssets = new ImageAssetService(_store);
        ShowLogin();
    }

    private void ShowLogin(bool register = false)
    {
        StopFeedTimer();
        StopGamePromoTimer();
        _registerMode = register;
        _currentUser = null;
        RootContent.Children.Clear();
        RootContent.Background = BrushFrom("#F3F7F4");

        var outer = new Grid();
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.95, GridUnitType.Star) });

        var hero = new Border
        {
            Background = BrushFrom("#123C2E"),
            Padding = new Thickness(58),
            CornerRadius = new CornerRadius(0, 28, 28, 0)
        };
        var heroStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 540 };
        heroStack.Children.Add(TextBlockOf("ФАРМ-ПЛЮС 24", 38, "#FFFFFF", FontWeights.Bold));
        heroStack.Children.Add(TextBlockOf("АПТЕЧНЫЙ ТЕРМИНАЛ", 13, "#A8D9C1", FontWeights.SemiBold));
        heroStack.Children.Add(Spacer(28));
        heroStack.Children.Add(TextBlockOf("Здоровье начинается с понятного выбора.", 27, "#FFFFFF", FontWeights.SemiBold));
        heroStack.Children.Add(Spacer(10));
        heroStack.Children.Add(TextBlockOf("Подберите нужную позицию, ознакомьтесь с информацией и оформите резервирование.", 15, "#D5E7DE"));
        heroStack.Children.Add(Spacer(34));
        heroStack.Children.Add(Pill("АПТЕЧНЫЙ СЕРВИС", "#1F5944", "#BEEBD3"));
        hero.Child = heroStack;
        Grid.SetColumn(hero, 0);
        outer.Children.Add(hero);

        var authColumn = new Grid { Margin = new Thickness(38, 24, 38, 24) };
        var authCard = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(38),
            BorderBrush = BrushFrom("#E3ECE6"),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 470,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var form = new StackPanel();
        form.Children.Add(TextBlockOf(register ? "Создать аккаунт" : "С возвращением", 27, "#17352B", FontWeights.Bold));
        form.Children.Add(TextBlockOf(register ? "Регистрация покупателя" : "Войди, чтобы продолжить работу", 13, "#708078"));
        form.Children.Add(Spacer(24));
        form.Children.Add(FieldLabel("Логин"));
        var username = new TextBox { Height = 42, FontSize = 14, Padding = new Thickness(12, 8, 12, 8), BorderBrush = BrushFrom("#DCE7E0"), BorderThickness = new Thickness(1), Background = BrushFrom("#FBFDFC") };
        form.Children.Add(username);

        TextBox? displayName = null;
        if (register)
        {
            form.Children.Add(Spacer(12));
            form.Children.Add(FieldLabel("Отображаемое имя"));
            displayName = new TextBox { Height = 42, FontSize = 14, Padding = new Thickness(12, 8, 12, 8), BorderBrush = BrushFrom("#DCE7E0"), BorderThickness = new Thickness(1), Background = BrushFrom("#FBFDFC") };
            form.Children.Add(displayName);
        }

        form.Children.Add(Spacer(12));
        form.Children.Add(FieldLabel("Пароль"));
        var password = new PasswordBox { Height = 42, FontSize = 14, Padding = new Thickness(12, 8, 12, 8), BorderBrush = BrushFrom("#DCE7E0"), BorderThickness = new Thickness(1), Background = BrushFrom("#FBFDFC") };
        form.Children.Add(password);

        PasswordBox? confirm = null;
        if (register)
        {
            form.Children.Add(Spacer(12));
            form.Children.Add(FieldLabel("Повтори пароль"));
            confirm = new PasswordBox { Height = 42, FontSize = 14, Padding = new Thickness(12, 8, 12, 8), BorderBrush = BrushFrom("#DCE7E0"), BorderThickness = new Thickness(1), Background = BrushFrom("#FBFDFC") };
            form.Children.Add(confirm);
        }

        form.Children.Add(Spacer(18));
        var primary = ActionButton(register ? "Создать аккаунт" : "Войти", "#16845B", "#FFFFFF");
        primary.Height = 46;
        primary.Click += (_, _) =>
        {
            if (register)
            {
                if (confirm is null || password.Password != confirm.Password)
                {
                    ShowNotice("Пароли не совпадают.", true);
                    return;
                }
                var result = _store.Register(username.Text, displayName?.Text ?? username.Text, password.Password);
                ShowNotice(result.Message, !result.Success);
                if (result.Success)
                {
                    _currentUser = result.User;
                    AudioService.PlayRegistrationSuccess();
                    BuildShell();
                }
            }
            else
            {
                var user = _store.Authenticate(username.Text, password.Password);
                if (user is null)
                {
                    ShowNotice("Неверный логин или пароль.", true);
                    return;
                }
                _currentUser = user;
                AudioService.PlayLoginSuccess();
                BuildShell();
            }
        };
        form.Children.Add(primary);
        form.Children.Add(Spacer(12));
        var switchButton = FlatTextButton(register ? "Уже есть аккаунт? Войти" : "Нет аккаунта? Зарегистрироваться");
        switchButton.Click += (_, _) => ShowLogin(!register);
        form.Children.Add(switchButton);
        form.Children.Add(Spacer(24));

        if (!register)
        {
            // Default service accounts are provisioned locally; credentials are not exposed on the public sign-in screen.
        }
        else
        {
            form.Children.Add(TextBlockOf("Новый аккаунт получает стартовый баланс, заданный администратором. Роль покупателя назначается автоматически.", 11, "#718078"));
        }

        authCard.Child = form;
        authColumn.Children.Add(authCard);
        Grid.SetColumn(authColumn, 1);
        outer.Children.Add(authColumn);
        RootContent.Children.Add(outer);
        _loginUserBox = username;
        _loginPasswordBox = password;
        username.Focus();
    }

    private void BuildShell()
    {
        StopFeedTimer();
        StopGamePromoTimer();
        if (_currentUser is null) { ShowLogin(); return; }
        RootContent.Children.Clear();
        Title = T("Фарм-Плюс 24");
        bool dark = _gameMode;
        RootContent.Background = BrushFrom(dark ? "#0C111B" : "#F3F7F4");

        var shell = new Grid();
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(78) });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var header = new Border
        {
            Background = BrushFrom(dark ? "#151B28" : "#FFFFFF"),
            BorderBrush = BrushFrom(dark ? "#293449" : "#E3EBE5"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(24, 10, 24, 10)
        };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var brand = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(TextBlockOf(T("ФАРМ-ПЛЮС 24"), 18, dark ? "#FFFFFF" : "#17352B", FontWeights.Bold));
        brand.Children.Add(TextBlockOf(T(dark ? "GAME ZONE" : "АПТЕЧНАЯ СЕТЬ · ТЕРМИНАЛ"), 9, dark ? "#50BFFF" : "#16845B", FontWeights.Bold));
        headerGrid.Children.Add(brand);


        _balanceText = null;
        if (_gameMode)
        {
            var balancePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 22, 0) };
            _rewardImageButton = new Button
            {
                Content = "▶ Посмотреть картинку",
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 12, 0),
                Background = BrushFrom("#176B43"),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Visibility = (_currentUser.FarmCoins < 1_000 && _currentUser.RewardImageViewsUsed < 3) ? Visibility.Visible : Visibility.Collapsed
            };
            _rewardImageButton.Click += (_, _) => ShowRewardImage();
            balancePanel.Children.Add(_rewardImageButton);
            balancePanel.Children.Add(TextBlockOf("✦", 18, "#E4B84F", FontWeights.Bold));
            _balanceText = TextBlockOf($"{_currentUser.FarmCoins:N0} FC", 14, "#F5D98C", FontWeights.Bold);
            balancePanel.Children.Add(_balanceText);
            Grid.SetColumn(balancePanel, 1);
            headerGrid.Children.Add(balancePanel);
        }

        var identity = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        identity.Children.Add(TextBlockOf(_currentUser.DisplayName, 13, dark ? "#F4F7FF" : "#254136", FontWeights.SemiBold));
        identity.Children.Add(TextBlockOf(RoleName(_currentUser.Role), 10, dark ? "#9AA6BE" : "#84938A"));
        Grid.SetColumn(identity, _gameMode ? 2 : 1);
        headerGrid.Children.Add(identity);

        var logout = SmallModeButton(T("ВЫЙТИ"), false);
        logout.Click += (_, _) => { _currentUser = null; _gameMode = false; ShowLogin(); };
        Grid.SetColumn(logout, _gameMode ? 3 : 2);
        headerGrid.Children.Add(logout);
        header.Child = headerGrid;
        Grid.SetRow(header, 0);
        shell.Children.Add(header);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var side = new Border { Background = BrushFrom(dark ? "#121A28" : "#FFFFFF"), BorderBrush = BrushFrom(dark ? "#293449" : "#E3EBE5"), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(14, 22, 14, 18) };
        var nav = new StackPanel();
        nav.Children.Add(TextBlockOf(T(dark ? "ИГРОВАЯ ЗОНА" : "АПТЕЧНЫЙ ТЕРМИНАЛ"), 10, dark ? "#6DCBFF" : "#8B9A90", FontWeights.Bold));
        nav.Children.Add(Spacer(14));

        if (!_gameMode)
        {
            AddNav(nav, "▦", T("Каталог препаратов"), "catalog");
            AddNav(nav, "◷", T("Мои резервирования"), "my-reservations");
            if (_currentUser.Role is UserRole.Pharmacist or UserRole.Administrator)
                AddNav(nav, "✓", T("Очередь резервов"), "staff-reservations");
            if (_currentUser.Role == UserRole.Administrator)
                AddNav(nav, "⚙", T("Панель администратора"), "admin");
            nav.Children.Add(Spacer(18));
            nav.Children.Add(TextBlockOf(T("СЕРВИС"), 9, "#9AA79F", FontWeights.Bold));
            nav.Children.Add(Spacer(8));
            nav.Children.Add(TextBlockOf(T("F1 — помощь\nF5 — обновить экран\nCtrl+F — поиск\nEsc — назад к каталогу"), 11, "#8A9890"));
        }
        else
        {
            AddNav(nav, "✦", T("Аптечки"), "cases");
            AddNav(nav, "⟳", T("Апгрейдер здоровья"), "upgrader");
            AddNav(nav, "▤", T("Инвентарь"), "inventory");
            if (_currentUser.Role == UserRole.Administrator)
                AddNav(nav, "⚙", T("Администрирование"), "admin");
            nav.Children.Add(Spacer(18));
            nav.Children.Add(TextBlockOf(T("ИГРОВАЯ ЭКОНОМИКА"), 9, "#929BB0", FontWeights.Bold));
            nav.Children.Add(Spacer(8));
            nav.Children.Add(TextBlockOf(T("Коины начисляются за достижения. Выпавшие предметы можно хранить, продавать или использовать в апгрейдере."), 11, "#8995AB"));
        }
        side.Child = nav;
        Grid.SetColumn(side, 0);
        body.Children.Add(side);

        _contentHost = new Grid { Margin = new Thickness(26, 22, 26, 24) };
        Grid.SetColumn(_contentHost, 1);
        body.Children.Add(_contentHost);
        Grid.SetRow(body, 1);
        shell.Children.Add(body);
        RootContent.Children.Add(shell);

        var modeButton = new Button
        {
            Content = _gameMode ? "↓" : "↑",
            Width = 62,
            Height = 62,
            FontSize = 30,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            Background = BrushFrom(_gameMode ? "#1768C7" : "#0879D9"),
            BorderBrush = BrushFrom("#50C8FF"),
            BorderThickness = new Thickness(2),
            Padding = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = T(_gameMode ? "Вернуться в аптечный режим" : "Открыть игровой режим"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 24, 22)
        };
        modeButton.Template = CreateRoundButtonTemplate();
        modeButton.Click += (_, _) => SwitchMode();
        Panel.SetZIndex(modeButton, 100);
        RootContent.Children.Add(modeButton);

        if (_gameMode)
        {
            double startOffset = Math.Max(720, ActualHeight);
            var transform = new TranslateTransform(0, startOffset);
            shell.RenderTransform = transform;
            shell.Loaded += (_, _) => transform.BeginAnimation(TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(startOffset, 0, TimeSpan.FromMilliseconds(460))
                { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
        }
        Navigate(_activePage);
    }

    private ControlTemplate CreateRoundButtonTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(31));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.EffectProperty, new System.Windows.Media.Effects.DropShadowEffect { Color = (Color)ColorConverter.ConvertFromString("#159DFF")!, BlurRadius = 24, ShadowDepth = 0, Opacity = 0.9 });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;
        return template;
    }

    private void SwitchMode()
    {
        _gameMode = !_gameMode;
        _activePage = _gameMode ? "cases" : "catalog";
        BuildShell();
    }

    private void AddNav(Panel panel, string glyph, string title, string page)
    {
        bool selected = _activePage == page;
        var button = new Button
        {
            Content = $"{glyph}     {title}",
            Height = 44,
            Margin = new Thickness(0, 3, 0, 3),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(13, 0, 10, 0),
            FontSize = 12,
            FontWeight = selected ? FontWeights.Bold : FontWeights.Medium,
            Foreground = BrushFrom(_gameMode ? (selected ? "#FFFFFF" : "#B7C0D2") : (selected ? "#FFFFFF" : "#53665C")),
            Background = BrushFrom(_gameMode ? (selected ? "#5946B7" : "#171C28") : (selected ? "#16845B" : "#FFFFFF")),
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        button.Click += (_, _) => Navigate(page);
        panel.Children.Add(button);
    }

    private void Navigate(string page)
    {
        if (_currentUser is null) { ShowLogin(); return; }
        _activePage = page;
        StopFeedTimer();
        StopGamePromoTimer();
        if (_contentHost is null) return;
        switch (page)
        {
            case "catalog": ShowCatalog(); break;
            case "my-reservations": ShowMyReservations(); break;
            case "staff-reservations": ShowStaffReservations(); break;
            case "cases": ShowCases(); break;
            case "case-detail": ShowCaseDetail(); break;
            case "upgrader": ShowUpgrader(); break;
            case "inventory": ShowInventory(); break;
            case "admin": ShowAdmin(); break;
            default: ShowCatalog(); break;
        }
    }

    private void ShowCatalog()
    {
        var panel = PagePanel();
        panel.Children.Add(PageHeading("Каталог препаратов", "Найди нужную позицию по названию или категории."));
        var searchCard = Card();
        var searchRow = new StackPanel { Orientation = Orientation.Horizontal };
        var query = new TextBox { Width = 440, Height = 42, FontSize = 14, Padding = new Thickness(12, 9, 12, 7), VerticalContentAlignment = VerticalAlignment.Center, Text = "" };
        _catalogSearchBox = query;
        var search = ActionButton("Найти", "#16845B", "#FFFFFF");
        search.Height = 42;
        search.Margin = new Thickness(10, 0, 0, 0);
        var reset = SecondaryButton("Сбросить");
        reset.Height = 42;
        reset.Margin = new Thickness(8, 0, 0, 0);
        searchRow.Children.Add(query);
        searchRow.Children.Add(search);
        searchRow.Children.Add(reset);
        searchCard.Child = searchRow;
        panel.Children.Add(searchCard);

        var safety = new Border { Background = BrushFrom("#FFF8E8"), BorderBrush = BrushFrom("#F0E2BD"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 14) };
        safety.Child = TextBlockOf("Поиск по симптомам помогает сориентироваться в каталоге, но не подбирает лечение и не назначает препараты. Перед применением изучите официальную инструкцию и проконсультируйтесь с врачом или фармацевтом.", 11, "#775B1A");
        panel.Children.Add(safety);

        var searchStatus = TextBlockOf("Введите название и нажмите «Найти».", 11, _gameMode ? "#AEB8CA" : "#75877D");
        searchStatus.Margin = new Thickness(0, 0, 0, 8);
        panel.Children.Add(searchStatus);
        var resultGrid = CreateDataGrid<CatalogRow>(Array.Empty<CatalogRow>(),
            ("Наименование", "Name", 300), ("Категория", "Category", 230), ("Остаток", "Stock", 90));
        resultGrid.Height = 300;
        panel.Children.Add(resultGrid);

        var selectedCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = BrushFrom("#E3EBE5"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 12, 0, 0)
        };
        var selectedLayout = new StackPanel { Orientation = Orientation.Horizontal };
        var selectedImage = new Border { Width = 92, Height = 92, Background = BrushFrom("#EAF2ED"), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 14, 0) };
        selectedImage.ClipToBounds = true;
        selectedImage.Child = CreateArtOrPlaceholder("", "АРТ\nЗАГЛУШКА", "#EAF2ED", "#16845B");
        var selectedDetails = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var selectedName = TextBlockOf("Выбери позицию в списке", 15, "#17352B", FontWeights.Bold);
        var selectedMeta = TextBlockOf("Категория и наличие появятся здесь.", 11, "#708078");
        var selectedPrice = TextBlockOf("Цена: не задана", 12, "#16845B", FontWeights.SemiBold);
        selectedDetails.Children.Add(selectedName);
        selectedDetails.Children.Add(selectedMeta);
        selectedDetails.Children.Add(selectedPrice);
        selectedLayout.Children.Add(selectedImage);
        selectedLayout.Children.Add(selectedDetails);
        selectedCard.Child = selectedLayout;
        panel.Children.Add(selectedCard);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var instructionButton = ActionButton("Инструкция / описание", "#254B3C", "#FFFFFF");
        var reserveButton = ActionButton("Зарезервировать", "#16845B", "#FFFFFF");
        reserveButton.IsEnabled = false;
        instructionButton.Margin = new Thickness(0, 0, 8, 0);
        actions.Children.Add(instructionButton);
        actions.Children.Add(reserveButton);
        panel.Children.Add(actions);

        var durationLabel = TextBlockOf("Срок резерва, мин:", 11, "#54665C", FontWeights.SemiBold);
        durationLabel.VerticalAlignment = VerticalAlignment.Center;
        durationLabel.Margin = new Thickness(8, 0, 6, 0);
        int reservationMin = Math.Clamp(_store.Data.Settings.ReservationMinMinutes, 1, 10_080);
        int reservationMax = Math.Clamp(_store.Data.Settings.ReservationMaxMinutes, reservationMin, 10_080);
        var durationMinutes = new TextBox { Width = 76, Height = 38, Text = Math.Clamp(60, reservationMin, reservationMax).ToString(CultureInfo.InvariantCulture), MaxLength = 5, ToolTip = T($"От {reservationMin} до {reservationMax} минут"), VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 5, 8, 5) };
        actions.Children.Add(durationLabel);
        actions.Children.Add(durationMinutes);

        async Task ApplySearchAsync()
        {
            search.IsEnabled = false;
            searchStatus.Text = T("Поиск в локальной базе препаратов…");
            searchStatus.Opacity = 0.45;
            var pulse = new System.Windows.Media.Animation.DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(320));
            searchStatus.BeginAnimation(OpacityProperty, pulse);
            await Task.Delay(320);
            string term = query.Text.Trim();
            IEnumerable<Product> found = _store.Data.Products.Where(p => p.IsVisible);
            if (term.Length > 0)
            {
                found = found.Where(p =>
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (p.IsFictional && "Особая линейка".Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                    (p.IsFictional && p.SearchTags.Any(tag => tag.Contains(term, StringComparison.OrdinalIgnoreCase))));
            }
            var rows = found.OrderBy(p => p.Name).Select(p => new CatalogRow(p.Id, p.Name, p.IsFictional ? "Особая линейка" : p.Category, p.GameValue, p.Stock, RarityName(p.Rarity), p.IsFictional)).ToList();
            resultGrid.ItemsSource = rows;
            UpdateSelectedProductCard();
            searchStatus.Opacity = 1;
            bool looksLikeSymptom = term.Length > 0 && new[] { "боль", "каш", "температур", "насморк", "голов", "тошнот", "давлен", "бессон", "тревог", "сыпь" }.Any(word => term.Contains(word, StringComparison.OrdinalIgnoreCase));
            searchStatus.Text = T(rows.Count == 0
                ? (looksLikeSymptom ? "Запрос похож на медицинский симптом. Терминал не подбирает лечение и не назначает препараты; обратись к врачу или фармацевту. Можно уточнить поиск по названию или категории." : "Ничего не найдено. Проверь название или попробуй другую категорию.")
                : $"Найдено позиций: {rows.Count}.");
            if (term.Length > 0 && rows.Count > 0) AudioService.PlayFound();
            search.IsEnabled = true;
        }
        resultGrid.ItemsSource = _store.Data.Products.Where(p => p.IsVisible).OrderBy(p => p.Name).Select(p => new CatalogRow(p.Id, p.Name, p.IsFictional ? "Особая линейка" : p.Category, p.GameValue, p.Stock, RarityName(p.Rarity), p.IsFictional)).ToList();
        void UpdateSelectedProductCard()
        {
            if (resultGrid.SelectedItem is not CatalogRow row || _store.FindProduct(row.ProductId) is not Product product)
            {
                selectedName.Text = T("Выбери позицию в списке");
                selectedMeta.Text = T("Категория и наличие появятся здесь.");
                selectedPrice.Text = T("Цена: не задана");
                selectedImage.Child = CreateArtOrPlaceholder("", "АРТ\nЗАГЛУШКА", "#EAF2ED", "#16845B");
                reserveButton.IsEnabled = false;
                return;
            }
            selectedName.Text = T(product.Name);
            selectedMeta.Text = T($"{(product.IsFictional ? "Особая линейка" : product.Category)} · Остаток: {product.Stock}");
            selectedPrice.Text = T(product.IsFictional ? $"Номинал: {product.GameValue:N0} баллов · {RarityName(product.Rarity)}" : "Цена уточняется у фармацевта");
            selectedImage.Child = CreateArtOrPlaceholder(string.IsNullOrWhiteSpace(product.ImagePath) ? $"assets/products/product-{product.Id}.png" : product.ImagePath, $"АРТ\n{product.Id}", "#EAF2ED", "#16845B");
            reserveButton.IsEnabled = !product.IsFictional && product.Stock > 0;
        }
        resultGrid.SelectionChanged += (_, _) => UpdateSelectedProductCard();
        search.Click += async (_, _) => await ApplySearchAsync();
        reset.Click += (_, _) => { query.Clear(); resultGrid.ItemsSource = _store.Data.Products.Where(p => p.IsVisible).OrderBy(p => p.Name).Select(p => new CatalogRow(p.Id, p.Name, p.IsFictional ? "Особая линейка" : p.Category, p.GameValue, p.Stock, RarityName(p.Rarity), p.IsFictional)).ToList(); searchStatus.Text = T("Каталог сброшен."); UpdateSelectedProductCard(); };
        query.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ApplySearchAsync(); };
        instructionButton.Click += (_, _) =>
        {
            if (resultGrid.SelectedItem is not CatalogRow row || _store.FindProduct(row.ProductId) is not Product product)
            {
                ShowNotice("Сначала выбери позицию в каталоге.", true); return;
            }
            string generalInfo = T(TextDocumentService.Load("Content/safe-catalog-rules.txt"));
            MessageBox.Show(this, T($"{product.Name}\n\n{product.Description}\n\n{product.Instruction}\n\n--- ПРАВИЛА КАТАЛОГА ---\n{generalInfo}"), T("Карточка каталога"), MessageBoxButton.OK, MessageBoxImage.Information);
            AudioService.PlayFound();
        };
        reserveButton.Click += (_, _) =>
        {
            if (resultGrid.SelectedItem is not CatalogRow row || _store.FindProduct(row.ProductId) is not Product product)
            {
                ShowNotice("Сначала выбери позицию в каталоге.", true); return;
            }
            int minMinutes = Math.Clamp(_store.Data.Settings.ReservationMinMinutes, 1, 10_080);
            int maxMinutes = Math.Clamp(_store.Data.Settings.ReservationMaxMinutes, minMinutes, 10_080);
            if (!int.TryParse(durationMinutes.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) || minutes < minMinutes || minutes > maxMinutes)
            {
                ShowNotice($"Укажи срок от {minMinutes} до {maxMinutes} минут.", true);
                return;
            }
            var result = _reservations.Create(_currentUser!.Id, product.Id, TimeSpan.FromMinutes(minutes));
            if (result.Success) AudioService.PlayOrderReserved(); else AudioService.PlayError();
            ShowNotice(result.Message, !result.Success);
        };
        SetContent(panel);
    }

    private void ShowMyReservations()
    {
        _store.ExpireReservations();
        var panel = PagePanel();
        panel.Children.Add(PageHeading("Мои резервирования", "Резерв временно удерживает доступный остаток и может быть отменён до обработки фармацевтом."));
        var rows = _store.Data.Reservations.Where(r => r.UserId == _currentUser!.Id).OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new ReservationRow(r.Id, _store.FindProduct(r.ProductId)?.Name ?? "Удалённая позиция", r.Quantity, r.CreatedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), r.ExpiresAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), r.Status)).ToList();
        var grid = CreateReservationGrid(rows);
        grid.Height = 430;
        panel.Children.Add(grid);
        var cancel = ActionButton("Отменить выбранный резерв", "#A34747", "#FFFFFF");
        cancel.Margin = new Thickness(0, 12, 0, 0);
        cancel.Click += (_, _) =>
        {
            if (grid.SelectedItem is not ReservationRow row) { ShowNotice("Выбери резерв.", true); return; }
            var result = _reservations.Cancel(_currentUser!.Id, row.Id);
            ShowNotice(result.Message, !result.Success);
            ShowMyReservations();
        };
        panel.Children.Add(cancel);
        SetContent(panel);
    }

    private void ShowStaffReservations()
    {
        if (_currentUser!.Role is not (UserRole.Pharmacist or UserRole.Administrator)) { ShowCatalog(); return; }
        _store.ExpireReservations();
        var panel = PagePanel();
        panel.Children.Add(PageHeading("Очередь резервов", "Фармацевт подтверждает выдачу. Подтверждение уменьшает складской остаток."));
        var rows = _store.Data.Reservations.OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new ReservationRow(r.Id, _store.FindProduct(r.ProductId)?.Name ?? "Удалённая позиция", r.Quantity,
                _store.FindUser(r.UserId)?.DisplayName ?? "Неизвестный пользователь", r.ExpiresAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), r.Status)).ToList();
        var grid = CreateReservationGrid(rows);
        grid.Height = 440;
        panel.Children.Add(grid);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        var complete = ActionButton("Подтвердить выдачу", "#16845B", "#FFFFFF");
        var cancel = ActionButton("Отменить резерв", "#A34747", "#FFFFFF");
        cancel.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(complete);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        complete.Click += (_, _) =>
        {
            if (grid.SelectedItem is not ReservationRow row) { ShowNotice("Выбери резерв.", true); return; }
            var result = _reservations.Complete(row.Id);
            ShowNotice(result.Message, !result.Success);
            ShowStaffReservations();
        };
        cancel.Click += (_, _) =>
        {
            if (grid.SelectedItem is not ReservationRow row) { ShowNotice("Выбери резерв.", true); return; }
            var result = _reservations.StaffCancel(row.Id);
            ShowNotice(result.Message, !result.Success);
            ShowStaffReservations();
        };
        SetContent(panel);
    }

    private void ShowCases()
    {
        if (!_gameMode) { _gameMode = true; _activePage = "cases"; BuildShell(); return; }
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.15, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
        var left = new StackPanel();
        left.Children.Add(PageHeading(T("Аптечки"), T("Выбери кейс, посмотри содержимое и открой его за Фарма Коины.")));
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        int index = 0;
        foreach (var caseDefinition in _store.Data.Cases.Where(c => c.IsActive).OrderBy(c => c.Name))
        {
            index++;
            var card = new Border { Width = 252, Height = 220, Margin = new Thickness(0, 0, 14, 14), Background = BrushFrom("#182233"), BorderBrush = BrushFrom(caseDefinition.Accent), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(14), Cursor = Cursors.Hand };
            var stack = new StackPanel();
            var art = new Border { Height = 96, Background = BrushFrom("#202C40"), CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 0, 10), ClipToBounds = true };
            string caseArtPath = string.IsNullOrWhiteSpace(caseDefinition.ImagePath) ? DefaultCaseImagePath(caseDefinition, index) : caseDefinition.ImagePath;
            art.Child = CreateArtOrPlaceholder(caseArtPath, "АРТ КЕЙСА", "#202C40", caseDefinition.Accent);
            stack.Children.Add(art);
            stack.Children.Add(TextBlockOf(caseDefinition.Name, 14, "#FFFFFF", FontWeights.Bold));
            stack.Children.Add(TextBlockOf(caseDefinition.Description, 10, "#AEB8CA"));
            stack.Children.Add(Spacer(8));
            var footer = new DockPanel();
            var drops = TextBlockOf($"{caseDefinition.Rewards.Count} наград", 10, "#AEB8CA", FontWeights.SemiBold);
            DockPanel.SetDock(drops, Dock.Right); footer.Children.Add(drops);
            footer.Children.Add(TextBlockOf($"✦ {caseDefinition.Price:N0} FC", 12, caseDefinition.Accent, FontWeights.Bold));
            stack.Children.Add(footer);
            card.Child = stack;
            card.MouseLeftButtonUp += (_, _) => { _selectedCaseId = caseDefinition.Id; Navigate("case-detail"); };
            wrap.Children.Add(card);
        }
        for (int slot = _store.Data.Cases.Count + 1; slot <= 10; slot++)
        {
            var placeholder = new Border { Width = 252, Height = 220, Margin = new Thickness(0, 0, 14, 14), Background = BrushFrom("#131B29"), BorderBrush = BrushFrom("#30394B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(14), Opacity = 0.75 };
            var stack = new StackPanel();
            var art = new Border { Height = 96, Background = BrushFrom("#202A3A"), CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 0, 10) };
            art.Child = CreateArtOrPlaceholder($"assets/cases/case-{slot:00}.png", "СКОРО", "#202A3A", "#9AA6BE");
            stack.Children.Add(art);
            stack.Children.Add(TextBlockOf($"Аптечка #{slot:00}", 14, "#C2CAD9", FontWeights.Bold));
            stack.Children.Add(TextBlockOf("Этот слот можно заполнить в панели администратора.", 10, "#8995AB"));
            stack.Children.Add(Spacer(8));
            stack.Children.Add(TextBlockOf("СКОРО", 10, "#718097", FontWeights.Bold));
            placeholder.Child = stack;
            wrap.Children.Add(placeholder);
        }
        left.Children.Add(wrap);

        var medvedPromo = new Border
        {
            Background = new LinearGradientBrush(
                ColorFrom("#25203B"), ColorFrom("#713A35"), 0),
            BorderBrush = BrushFrom("#F3A64A"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 8, 0, 16),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = ColorFrom("#E58B43"), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.28 }
        };
        var promoGrid = new Grid();
        promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        promoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var promoBonus = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        promoBonus.Children.Add(TextBlockOf("🐻  БОНУС ДЛЯ СВОИХ", 10, "#FFE0A3", FontWeights.Bold));
        promoBonus.Children.Add(TextBlockOf("+3 ФРИ СПИНА", 21, "#FFFFFF", FontWeights.ExtraBold));
        promoBonus.Children.Add(TextBlockOf("К КАЖДОЙ АПТЕЧКЕ", 10, "#FFE0A3", FontWeights.Bold));
        Grid.SetColumn(promoBonus, 0);
        promoGrid.Children.Add(promoBonus);

        var promoTimerPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        promoTimerPanel.Children.Add(TextBlockOf("БОНУС ОБНОВИТСЯ ЧЕРЕЗ", 9, "#FFE0A3", FontWeights.Bold));
        var promoTimerText = TextBlockOf("00:11:27", 30, "#FFFFFF", FontWeights.ExtraBold);
        promoTimerText.FontFamily = new FontFamily("Consolas");
        promoTimerPanel.Children.Add(promoTimerText);
        Grid.SetColumn(promoTimerPanel, 1);
        promoGrid.Children.Add(promoTimerPanel);

        var promoCodePanel = new Border
        {
            Background = new LinearGradientBrush(ColorFrom("#FFCA55"), ColorFrom("#F36B43"), 0),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(14, 8, 14, 8),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var promoCodeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        promoCodeStack.Children.Add(TextBlockOf("ИСПОЛЬЗУЙ ПРОМОКОД", 9, "#4B2630", FontWeights.Bold));
        promoCodeStack.Children.Add(TextBlockOf("MEDVED", 22, "#FFFFFF", FontWeights.ExtraBold));
        promoCodePanel.Child = promoCodeStack;
        Grid.SetColumn(promoCodePanel, 2);
        promoGrid.Children.Add(promoCodePanel);
        medvedPromo.Child = promoGrid;
        left.Children.Add(medvedPromo);

        // The countdown is a repeating visual cycle, not an offer expiry.
        TimeSpan promoCycle = TimeSpan.FromMinutes(11) + TimeSpan.FromSeconds(27);
        DateTime promoCycleEndsAt = DateTime.UtcNow.Add(promoCycle);
        _gamePromoTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _gamePromoTimer.Tick += (_, _) =>
        {
            TimeSpan remaining = promoCycleEndsAt - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                promoCycleEndsAt = DateTime.UtcNow.Add(promoCycle);
                remaining = promoCycle;
            }
            promoTimerText.Text = $"{(int)remaining.TotalHours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
        };
        _gamePromoTimer.Start();

        var faqCard = new Border
        {
            Background = BrushFrom("#151E2D"),
            BorderBrush = BrushFrom("#34445E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var faqStack = new StackPanel();
        var faqHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        faqHeader.Children.Add(new Image { Source = LoadBrandImage("faq-icon.png"), Width = 54, Height = 54, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 12, 0) });
        var faqTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        faqTitles.Children.Add(TextBlockOf("ЧАСТО ЗАДАВАЕМЫЕ ВОПРОСЫ", 12, "#FFFFFF", FontWeights.Bold));
        faqTitles.Children.Add(TextBlockOf("FAQ ДЛЯ ТЕХ, КТО СЛИШКОМ МНОГО СПРАШИВАЕТ", 8, "#65BFFF", FontWeights.Bold));
        faqHeader.Children.Add(faqTitles);
        faqStack.Children.Add(faqHeader);
        AddFaqItem(faqStack, "ЧТО ЭТО?!", "Это казик, детка: виртуальные аптечки, рандом, блёстки надежды и тот самый момент, когда удача либо обнимает, либо делает вид, что не знакома.");
        AddFaqItem(faqStack, "Кто такой бустер?!", "Бустер — мемный челик, который появляется с энергией главного героя и уверенностью человека, уже видевшего все исходы рулетки. Подкручивает атмосферу, раздаёт советы уровня «брат, ща залетит» и исчезает ровно перед ответственностью. Легенда? Возможно. Надёжный источник прогнозов? Ну-у-у.");
        AddFaqItem(faqStack, "Кто такой король белого медведя?!", "Тюнин Роман. Тут без дополнительных вопросов: корона сидит крепко, медведь одобряет.");
        faqStack.Children.Add(TextBlockOf("Если остались вопросы — оставьте их при себе <3", 11, "#E4B84F", FontWeights.Bold));
        faqCard.Child = faqStack;
        left.Children.Add(faqCard);

        Grid.SetColumn(left, 0); layout.Children.Add(left);

        var feed = new Border { Background = BrushFrom("#151E2D"), BorderBrush = BrushFrom("#2B374B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(16), Margin = new Thickness(18, 0, 0, 0) };
        var feedStack = new StackPanel();
        feedStack.Children.Add(TextBlockOf("ЛЕНТА ВЫПАДЕНИЙ", 13, "#FFFFFF", FontWeights.Bold));
        feedStack.Children.Add(TextBlockOf("ПОСЛЕДНИЕ НАХОДКИ · ЛЕНТА СОБЫТИЙ", 8, "#65BFFF", FontWeights.Bold));
        feedStack.Children.Add(Spacer(10));
        _feedItems = new StackPanel();
        feedStack.Children.Add(_feedItems);
        feed.Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = feedStack };
        Grid.SetColumn(feed, 1); layout.Children.Add(feed);
        SetContent(layout);
        StartFeedTimer();
    }

    private BitmapImage LoadBrandImage(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "branding", fileName);
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path, UriKind.Absolute);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void AddFaqItem(Panel parent, string question, string answer)
    {
        var expander = new Expander
        {
            Header = question,
            IsExpanded = false,
            Foreground = BrushFrom("#F0D18B"),
            Background = BrushFrom("#1B2739"),
            BorderBrush = BrushFrom("#34445E"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 7),
            FontWeight = FontWeights.SemiBold
        };
        expander.Content = new TextBlock
        {
            Text = answer,
            TextWrapping = TextWrapping.Wrap,
            Foreground = BrushFrom("#C0CADB"),
            FontSize = 11,
            Margin = new Thickness(0, 8, 0, 2)
        };
        parent.Children.Add(expander);
    }

    private void ShowCaseDetail()
    {
        if (!_gameMode) { Navigate("cases"); return; }
        if (_selectedCaseId is null || _store.FindCase(_selectedCaseId) is not CaseDefinition caseDefinition || !caseDefinition.IsActive)
        {
            _activePage = "cases"; ShowCases(); return;
        }

        var panel = PagePanel();
        var back = SecondaryButton("←  К списку аптечек");
        back.HorizontalAlignment = HorizontalAlignment.Left;
        back.Margin = new Thickness(0, 0, 0, 12);
        back.Click += (_, _) => Navigate("cases");
        panel.Children.Add(back);

        var hero = new Border { Background = BrushFrom("#182233"), BorderBrush = BrushFrom(caseDefinition.Accent), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, 16) };
        var heroGrid = new Grid();
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var heroArt = new Border { Height = 174, Width = 196, Background = BrushFrom("#202C40"), CornerRadius = new CornerRadius(14), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
        int caseNumber = _store.Data.Cases.FindIndex(c => c.Id == caseDefinition.Id) + 1;
        string caseArtPath = string.IsNullOrWhiteSpace(caseDefinition.ImagePath) ? DefaultCaseImagePath(caseDefinition, caseNumber) : caseDefinition.ImagePath;
        heroArt.Child = CreateArtOrPlaceholder(caseArtPath, "АРТ КЕЙСА", "#202C40", caseDefinition.Accent);
        heroGrid.Children.Add(heroArt);
        var heroInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
        heroInfo.Children.Add(TextBlockOf(caseDefinition.Name, 26, "#FFFFFF", FontWeights.Bold));
        heroInfo.Children.Add(TextBlockOf(caseDefinition.Description, 13, "#B7C2D3"));
        heroInfo.Children.Add(Spacer(10));
        heroInfo.Children.Add(TextBlockOf($"{caseDefinition.Rewards.Count} уникальных предметов · {caseDefinition.Price:N0} FC за открытие", 12, caseDefinition.Accent, FontWeights.Bold));
        Grid.SetColumn(heroInfo, 1); heroGrid.Children.Add(heroInfo); hero.Child = heroGrid;
        panel.Children.Add(hero);

        var openCard = Card("#151E2D", "#2C3A50");
        var openStack = new StackPanel();
        openStack.Children.Add(TextBlockOf("ОТКРЫТИЕ КЕЙСА", 11, "#65BFFF", FontWeights.Bold));
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 10) };
        var amountPicker = new ComboBox { Width = 170, Height = 40, FontSize = 13, Background = BrushFrom("#202B3D"), Foreground = BrushFrom("#F3F6FC") };
        foreach (int amount in new[] { 1, 2, 5, 10 }) amountPicker.Items.Add(new ComboBoxItem { Content = T($"{amount}× аптечка"), Tag = amount });
        ConfigureComboBoxPalette(amountPicker, dark: true);
        amountPicker.SelectedIndex = 0;
        controls.Children.Add(amountPicker);
        var total = TextBlockOf($"Стоимость: {caseDefinition.Price:N0} FC", 13, "#F3D889", FontWeights.Bold);
        total.VerticalAlignment = VerticalAlignment.Center; total.Margin = new Thickness(18, 0, 0, 0);
        controls.Children.Add(total);
        openStack.Children.Add(controls);

        var rouletteScroll = new ScrollViewer { Height = 176, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = BrushFrom("#0F1724"), Padding = new Thickness(0), ClipToBounds = true };
        rouletteScroll.Content = new Border { Height = 156, Background = BrushFrom("#111B2B"), CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 8, 0, 8), Child = TextBlockOf("РУЛЕТКА ГОТОВА К ЗАПУСКУ", 12, "#8495B1", FontWeights.Bold) };
        var rouletteFrame = new Grid { Height = 176, ClipToBounds = true };
        rouletteFrame.Children.Add(rouletteScroll);
        var rouletteNeedle = new Border { Width = 3, Background = BrushFrom("#62C8FF"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Stretch, IsHitTestVisible = false };
        rouletteFrame.Children.Add(rouletteNeedle);
        openStack.Children.Add(rouletteFrame);
        var status = TextBlockOf("Выбери количество и нажми «Открыть».", 12, "#D5DCEC", FontWeights.SemiBold);
        status.Margin = new Thickness(0, 2, 0, 8);
        openStack.Children.Add(status);
        var openButton = ActionButton("ОТКРЫТЬ АПТЕЧКУ", "#1768C7", "#FFFFFF");
        openButton.Height = 46; openButton.HorizontalAlignment = HorizontalAlignment.Left;
        openStack.Children.Add(openButton);
        openCard.Child = openStack;
        panel.Children.Add(openCard);

        var resultHeader = TextBlockOf("РЕЗУЛЬТАТЫ ОТКРЫТИЯ", 11, "#65BFFF", FontWeights.Bold);
        resultHeader.Margin = new Thickness(0, 14, 0, 8);
        panel.Children.Add(resultHeader);
        var results = new WrapPanel();
        panel.Children.Add(results);

        amountPicker.SelectionChanged += (_, _) =>
        {
            int count = amountPicker.SelectedItem is ComboBoxItem item && item.Tag is int n ? n : 1;
            total.Text = T($"Стоимость: {(long)caseDefinition.Price * count:N0} FC");
        };

        openButton.Click += async (_, _) =>
        {
            if (amountPicker.SelectedItem is not ComboBoxItem item || item.Tag is not int count) return;
            openButton.IsEnabled = false;
            results.Children.Clear();
            total.Text = T($"Списание: {(long)caseDefinition.Price * count:N0} FC");
            status.Text = T("Определяем результат и подготавливаем рулетку…");
            var operation = _game.OpenCase(_currentUser!.Id, caseDefinition.Id, count);
            if (!operation.Success || operation.Result is null)
            {
                status.Text = T(operation.Message);
                AudioService.PlayError();
                ShowNotice(operation.Message, true);
                openButton.IsEnabled = true;
                return;
            }

            var result = operation.Result;
            for (int i = 0; i < result.Drops.Count; i++)
            {
                var drop = result.Drops[i];
                status.Text = T(count > 1 ? $"ПРОКРУТКА {i + 1} ИЗ {count}" : "РУЛЕТКА ВРАЩАЕТСЯ");
                await AnimateCaseRouletteAsync(rouletteScroll, caseDefinition, drop);
                var product = _store.FindProduct(drop.ProductId);
                results.Children.Add(BuildRewardResultCard(product, drop));
            }
            status.Text = T($"Готово! Списано {result.CoinsSpent:N0} FC · Бонус достижений +{result.CoinsAwarded:N0} FC");
            RefreshBalance();
            AudioService.PlaySuccess();
            ShowNotice("Открытие завершено. Выпавшие предметы находятся в инвентаре.", false);
            openButton.IsEnabled = true;
        };

        var contentsHeader = TextBlockOf("СОДЕРЖИМОЕ АПТЕЧКИ", 13, "#FFFFFF", FontWeights.Bold);
        contentsHeader.Margin = new Thickness(0, 20, 0, 8);
        panel.Children.Add(contentsHeader);
        var rewardCards = new WrapPanel();
        foreach (var reward in caseDefinition.Rewards.OrderByDescending(r => r.Weight))
        {
            var product = _store.FindProduct(reward.ProductId);
            if (product is null) continue;
            var rewardCard = new Border { Width = 176, Height = 210, Margin = new Thickness(0, 0, 10, 10), Background = BrushFrom("#182233"), BorderBrush = BrushFrom(RarityColor(product.Rarity)), BorderThickness = new Thickness(1, 1, 1, 3), CornerRadius = new CornerRadius(11), Padding = new Thickness(9) };
            var rewardStack = new StackPanel();
            var rewardArt = new Border { Height = 104, Background = BrushFrom("#202C40"), CornerRadius = new CornerRadius(7), ClipToBounds = true };
            rewardArt.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ ПРЕДМЕТА", "#202C40", RarityColor(product.Rarity));
            rewardStack.Children.Add(rewardArt);
            rewardStack.Children.Add(TextBlockOf(RarityName(product.Rarity).ToUpperInvariant(), 8, RarityColor(product.Rarity), FontWeights.Bold));
            rewardStack.Children.Add(TextBlockOf(product.Name, 10, "#F1F4FA", FontWeights.SemiBold));
            rewardStack.Children.Add(TextBlockOf($"{product.GameValue:N0} FC", 9, "#E4C878", FontWeights.Bold));
            rewardStack.Children.Add(TextBlockOf($"ШАНС {reward.Weight / 100d:F2}%", 9, "#70C5FF", FontWeights.Bold));
            rewardCard.Child = rewardStack;
            rewardCards.Children.Add(rewardCard);
        }
        panel.Children.Add(rewardCards);
        SetContent(panel);
    }

    private async Task AnimateCaseRouletteAsync(ScrollViewer viewport, CaseDefinition caseDefinition, DropResult actualDrop)
    {
        var track = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        const int targetIndex = 36;
        const int tileWidth = 136;
        const int tileMargin = 5;
        for (int i = 0; i < 48; i++)
        {
            string productId = i == targetIndex ? actualDrop.ProductId : PickWeightedReward(caseDefinition).ProductId;
            var product = _store.FindProduct(productId);
            if (product is null) continue;
            track.Children.Add(BuildRouletteTile(product, tileWidth));
        }
        viewport.Content = track;
        viewport.ScrollToHorizontalOffset(0);
        await Dispatcher.InvokeAsync(() => viewport.UpdateLayout(), DispatcherPriority.Loaded);
        await Task.Delay(30);
        double targetOffset = Math.Max(0, targetIndex * (tileWidth + tileMargin * 2) + tileMargin - (viewport.ActualWidth - tileWidth) / 2);
        const int frames = 180;
        for (int frame = 1; frame <= frames; frame++)
        {
            double t = frame / (double)frames;
            double eased = 1 - Math.Pow(1 - t, 5.0);
            viewport.ScrollToHorizontalOffset(targetOffset * eased);
            await Task.Delay(32);
        }
        viewport.ScrollToHorizontalOffset(targetOffset);
    }

    private CaseReward PickWeightedReward(CaseDefinition definition)
    {
        int total = definition.Rewards.Sum(x => x.Weight);
        int roll = Random.Shared.Next(Math.Max(1, total));
        int cumulative = 0;
        foreach (var reward in definition.Rewards)
        {
            cumulative += reward.Weight;
            if (roll < cumulative) return reward;
        }
        return definition.Rewards[^1];
    }

    private UIElement BuildRouletteTile(Product product, double width)
    {
        var outer = new Border { Width = width, Height = 142, Margin = new Thickness(5, 6, 5, 6), Background = BrushFrom("#1B2638"), BorderBrush = BrushFrom(RarityColor(product.Rarity)), BorderThickness = new Thickness(1, 1, 1, 3), CornerRadius = new CornerRadius(9), Padding = new Thickness(7) };
        var stack = new StackPanel();
        var art = new Border { Height = 78, Background = BrushFrom("#26364D"), CornerRadius = new CornerRadius(6), ClipToBounds = true };
        art.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ", "#26364D", RarityColor(product.Rarity));
        stack.Children.Add(art);
        stack.Children.Add(TextBlockOf(product.Name, 9, "#F1F4FA", FontWeights.SemiBold));
        stack.Children.Add(TextBlockOf($"{product.GameValue:N0} FC", 9, RarityColor(product.Rarity), FontWeights.Bold));
        outer.Child = stack;
        return outer;
    }

    private UIElement BuildRewardResultCard(Product? product, DropResult drop)
    {
        var card = new Border { Width = 190, Margin = new Thickness(0, 0, 10, 10), Background = BrushFrom("#1B2638"), BorderBrush = BrushFrom(RarityColor(drop.Rarity)), BorderThickness = new Thickness(1, 1, 1, 3), CornerRadius = new CornerRadius(12), Padding = new Thickness(11) };
        var stack = new StackPanel();
        var art = new Border { Height = 92, Background = BrushFrom("#26364D"), CornerRadius = new CornerRadius(8), ClipToBounds = true };
        art.Child = product is null ? CreateArtOrPlaceholder("", "АРТ", "#26364D", RarityColor(drop.Rarity)) : CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ", "#26364D", RarityColor(drop.Rarity));
        stack.Children.Add(art);
        stack.Children.Add(TextBlockOf(RarityName(drop.Rarity), 9, RarityColor(drop.Rarity), FontWeights.Bold));
        stack.Children.Add(TextBlockOf(drop.ProductName, 11, "#FFFFFF", FontWeights.SemiBold));
        stack.Children.Add(TextBlockOf($"{drop.GameValue:N0} FC", 10, "#F3D889", FontWeights.Bold));
        card.Child = stack;
        return card;
    }

    private void ShowUpgrader()
    {
        var panel = PagePanel();
        panel.Children.Add(PageHeading(T("Апгрейдер здоровья"), T("Выбери предметы из инвентаря и цель. Круг показывает шанс, стрелка прокручивается к результату.")));
        var warning = new Border { Background = BrushFrom("#182437"), BorderBrush = BrushFrom("#2B405B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 14) };
        warning.Child = TextBlockOf("Шанс = стоимость ставки / стоимость цели × 65%. Коэффициент сложности одинаково применяется к показателю и результату. Итог фиксируется до вращения.", 11, "#BBD0E8");
        panel.Children.Add(warning);

        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });

        // Initialize every control captured by event handlers before wiring any callbacks.
        // This keeps C# definite-assignment analysis happy and makes callback state explicit.
        var sourceValueText = TextBlockOf("Ставка: 0 FC", 11, "#D5E4F6", FontWeights.Bold);
        var wheelHost = new Grid { Width = 320, Height = 320, Margin = new Thickness(0, 12, 0, 8) };
        RotateTransform pointerRotation = new();
        var multiplierText = TextBlockOf("Множитель: —", 11, "#AFC4DC", FontWeights.SemiBold);
        var progress = TextBlockOf("Выбери ставку и цель", 11, "#DDE9F8", FontWeights.SemiBold);
        var progressFrame = new Border { Background = BrushFrom("#182437"), BorderBrush = BrushFrom("#2B405B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Child = progress, MinHeight = 58 };
        var upgradeButton = ActionButton("КРУТИТЬ АПГРЕЙД", "#0879D9", "#FFFFFF");
        var targetToggles = new List<ToggleButton>();
        var targetValueText = TextBlockOf("Цель: не выбрана", 11, "#D5E4F6", FontWeights.Bold);

        var inventoryPanel = new StackPanel();
        inventoryPanel.Children.Add(TextBlockOf("1. ТВОЯ СТАВКА", 12, "#70C5FF", FontWeights.Bold));
        inventoryPanel.Children.Add(TextBlockOf("Выбери несколько карточек · списывается по 1 экземпляру каждого предмета", 10, "#97A9C1"));
        var inventoryWrap = new WrapPanel();
        foreach (var row in _game.GetInventory(_currentUser!.Id))
        {
            var product = _store.FindProduct(row.ProductId);
            if (product is null || !product.IsFictional) continue;
            var toggle = new ToggleButton { Width = 166, Height = 156, Margin = new Thickness(4), Padding = new Thickness(0), Background = BrushFrom("#192538"), BorderBrush = BrushFrom("#31435E"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Tag = product.Id };
            var stack = new StackPanel { Margin = new Thickness(8) };
            var image = new Border { Height = 77, Background = BrushFrom("#26364D"), CornerRadius = new CornerRadius(7), ClipToBounds = true };
            image.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ", "#26364D", RarityColor(product.Rarity));
            stack.Children.Add(image);
            stack.Children.Add(TextBlockOf(product.Name, 10, "#F2F5FB", FontWeights.SemiBold));
            stack.Children.Add(TextBlockOf($"{row.GameValue:N0} FC  ·  x{row.Quantity}", 9, RarityColor(product.Rarity), FontWeights.Bold));
            toggle.Content = stack;
            toggle.Checked += (_, _) => { toggle.BorderBrush = BrushFrom("#49BDFE"); toggle.BorderThickness = new Thickness(2); UpdateUpgradePreview(); };
            toggle.Unchecked += (_, _) => { toggle.BorderBrush = BrushFrom("#31435E"); toggle.BorderThickness = new Thickness(1); UpdateUpgradePreview(); };
            inventoryWrap.Children.Add(toggle);
        }
        var inventoryScroll = new ScrollViewer { Height = 390, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = inventoryWrap, Background = BrushFrom("#111A28") };
        inventoryPanel.Children.Add(inventoryScroll);
        sourceValueText.Margin = new Thickness(0, 8, 0, 0);
        inventoryPanel.Children.Add(sourceValueText);
        Grid.SetColumn(inventoryPanel, 0); columns.Children.Add(inventoryPanel);

        var centerPanel = new StackPanel { Margin = new Thickness(12, 0, 12, 0), HorizontalAlignment = HorizontalAlignment.Center };
        var wheelTitle = TextBlockOf("ШАНС УСПЕХА", 12, "#70C5FF", FontWeights.Bold); wheelTitle.TextAlignment = TextAlignment.Center; centerPanel.Children.Add(wheelTitle);
        wheelHost.Children.Add(BuildChanceWheel(0, out pointerRotation));
        centerPanel.Children.Add(wheelHost);
        multiplierText.TextAlignment = TextAlignment.Center;
        centerPanel.Children.Add(multiplierText);
        progress.TextAlignment = TextAlignment.Center; progress.Margin = new Thickness(0, 10, 0, 8);
        centerPanel.Children.Add(progressFrame);
        upgradeButton.Height = 46; upgradeButton.Margin = new Thickness(0, 10, 0, 0); upgradeButton.IsEnabled = false;
        centerPanel.Children.Add(upgradeButton);
        Grid.SetColumn(centerPanel, 1); columns.Children.Add(centerPanel);

        var targetPanel = new StackPanel();
        targetPanel.Children.Add(TextBlockOf("2. ЖЕЛАЕМЫЙ ПРЕДМЕТ", 12, "#70C5FF", FontWeights.Bold));
        targetPanel.Children.Add(TextBlockOf("Выбери карточку с нужной стоимостью", 10, "#97A9C1"));
        var targetWrap = new WrapPanel();
        foreach (var product in _store.Data.Products.Where(p => p.IsVisible && p.IsFictional && p.GameValue > 0).OrderBy(p => p.GameValue).ThenBy(p => p.Name))
        {
            var toggle = new ToggleButton { Width = 166, Height = 156, Margin = new Thickness(4), Padding = new Thickness(0), Background = BrushFrom("#192538"), BorderBrush = BrushFrom("#31435E"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Tag = product.Id };
            var stack = new StackPanel { Margin = new Thickness(8) };
            var image = new Border { Height = 77, Background = BrushFrom("#26364D"), CornerRadius = new CornerRadius(7), ClipToBounds = true };
            image.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ", "#26364D", RarityColor(product.Rarity));
            stack.Children.Add(image);
            stack.Children.Add(TextBlockOf(product.Name, 10, "#F2F5FB", FontWeights.SemiBold));
            stack.Children.Add(TextBlockOf($"{product.GameValue:N0} FC", 9, RarityColor(product.Rarity), FontWeights.Bold));
            toggle.Content = stack;
            toggle.Checked += (_, _) =>
            {
                foreach (var other in targetToggles.Where(x => !ReferenceEquals(x, toggle))) other.IsChecked = false;
                toggle.BorderBrush = BrushFrom("#49BDFE"); toggle.BorderThickness = new Thickness(2); UpdateUpgradePreview();
            };
            toggle.Unchecked += (_, _) => { toggle.BorderBrush = BrushFrom("#31435E"); toggle.BorderThickness = new Thickness(1); UpdateUpgradePreview(); };
            targetToggles.Add(toggle); targetWrap.Children.Add(toggle);
        }
        var targetScroll = new ScrollViewer { Height = 390, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = targetWrap, Background = BrushFrom("#111A28") };
        targetPanel.Children.Add(targetScroll);
        targetValueText.Margin = new Thickness(0, 8, 0, 0);
        targetPanel.Children.Add(targetValueText);
        Grid.SetColumn(targetPanel, 2); columns.Children.Add(targetPanel);
        panel.Children.Add(columns);

        void UpdateUpgradePreview()
        {
            var selectedToggles = inventoryWrap.Children.OfType<ToggleButton>().Where(x => x.IsChecked == true).ToList();
            decimal stake = selectedToggles.Sum(x => _store.FindProduct((string)x.Tag)?.GameValue ?? 0m);
            var targetToggle = targetToggles.FirstOrDefault(x => x.IsChecked == true);
            var targetProduct = targetToggle is null ? null : _store.FindProduct((string)targetToggle.Tag);
            sourceValueText.Text = T($"Ставка: {stake:N0} FC · {selectedToggles.Count} предмет(а)");
            targetValueText.Text = T(targetProduct is null ? "Цель: не выбрана" : $"Цель: {targetProduct.GameValue:N0} FC");
            bool valid = selectedToggles.Count > 0 && targetProduct is not null && stake > 0 && stake < targetProduct.GameValue;
            double chance = valid ? GameService.CalculateUpgradeChanceBasisPoints(stake, targetProduct!.GameValue) / 100d : 0;
            wheelHost.Children.Clear(); wheelHost.Children.Add(BuildChanceWheel(chance, out pointerRotation));
            multiplierText.Text = T(valid ? $"Множитель: {(targetProduct!.GameValue / stake):F2}×" : "Множитель: —");
            progress.Text = T(valid ? $"Шанс успеха: {chance:F2}% · при неудаче ставка сгорает" : (stake >= (targetProduct?.GameValue ?? decimal.MaxValue) ? "Цель должна быть дороже ставки" : "Выбери предметы и цель"));
            upgradeButton.IsEnabled = valid;
        }

        upgradeButton.Click += async (_, _) =>
        {
            var selectedIds = inventoryWrap.Children.OfType<ToggleButton>().Where(x => x.IsChecked == true).Select(x => (string)x.Tag).ToList();
            var targetToggle = targetToggles.FirstOrDefault(x => x.IsChecked == true);
            if (selectedIds.Count == 0 || targetToggle is null) { ShowNotice("Выбери ставку и желаемый предмет.", true); return; }
            string targetId = (string)targetToggle.Tag;
            upgradeButton.IsEnabled = false;
            progress.Text = T("Результат зафиксирован. Запускаем вращение…");

            // GameService makes the single authoritative random roll and persists the operation before presentation.
            var operation = _game.TryUpgrade(_currentUser!.Id, selectedIds, targetId);
            if (!operation.Success || operation.Result is null)
            {
                progress.Text = operation.Message; ShowNotice(operation.Message, true); upgradeButton.IsEnabled = true; return;
            }
            var result = operation.Result;
            double sweep = Math.Clamp(result.ChancePercent / 100d * 360d, 0.01, 359.99);
            double stopAngle = result.Success
                ? Random.Shared.NextDouble() * sweep
                : sweep + Random.Shared.NextDouble() * (360d - sweep);
            double finalAngle = 360d * 7d + stopAngle;
            pointerRotation.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, finalAngle, TimeSpan.FromMilliseconds(2700))
            {
                EasingFunction = new System.Windows.Media.Animation.QuarticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
                FillBehavior = System.Windows.Media.Animation.FillBehavior.HoldEnd
            });
            await Task.Delay(2800);
            progress.Text = T(result.Success
                ? $"✓ УСПЕХ! Получен «{result.TargetName}» · шанс был {result.ChancePercent:F2}%"
                : $"✕ НЕУДАЧА · ставка {result.SourceValue:N0} FC потеряна · шанс был {result.ChancePercent:F2}%");
            progress.Foreground = BrushFrom(result.Success ? "#56E3A0" : "#FF8D8D");
            progressFrame.BorderBrush = BrushFrom(result.Success ? "#28B77A" : "#C95757");
            RefreshBalance();
            if (result.Success) AudioService.PlaySuccess(); else AudioService.PlayError();
            ShowNotice(result.Message, !result.Success);
            upgradeButton.Content = T("ОПЕРАЦИЯ ЗАВЕРШЕНА");
        };
        SetContent(panel);
    }

    private Grid BuildChanceWheel(double chancePercent, out RotateTransform pointerRotation)
    {
        const double size = 320;
        const double center = size / 2;
        const double radius = 137;
        var wheel = new Grid { Width = size, Height = size };
        wheel.Children.Add(new Ellipse { Width = 286, Height = 286, Fill = BrushFrom("#151F2E"), Stroke = BrushFrom("#43536D"), StrokeThickness = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        double sweep = Math.Clamp(chancePercent / 100d * 360d, 0.01, 359.99);
        var wedge = new System.Windows.Shapes.Path
        {
            Data = CreateSectorGeometry(center, center, radius, -90, sweep),
            Fill = BrushFrom("#21B879"),
            Stroke = BrushFrom("#7CF0BC"),
            StrokeThickness = 2,
            Width = size,
            Height = size,
            Stretch = Stretch.None,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        wheel.Children.Add(wedge);
        wheel.Children.Add(new Ellipse { Width = 18, Height = 18, Fill = BrushFrom("#F4F7FB"), Stroke = BrushFrom("#6BCBFF"), StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        var pointer = new System.Windows.Shapes.Line { X1 = center, Y1 = center, X2 = center, Y2 = 27, Stroke = BrushFrom("#FFFFFF"), StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        pointerRotation = new RotateTransform(0, center, center);
        pointer.RenderTransform = pointerRotation;
        wheel.Children.Add(pointer);
        var value = TextBlockOf($"{chancePercent:F2}%", 27, "#FFFFFF", FontWeights.Black);
        value.HorizontalAlignment = HorizontalAlignment.Center; value.VerticalAlignment = VerticalAlignment.Center; value.TextAlignment = TextAlignment.Center;
        value.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 12, ShadowDepth = 1, Opacity = 0.8 };
        wheel.Children.Add(value);
        var caption = TextBlockOf("ШАНС", 8, "#BDD0E5", FontWeights.Bold);
        caption.HorizontalAlignment = HorizontalAlignment.Center; caption.VerticalAlignment = VerticalAlignment.Center; caption.Margin = new Thickness(0, 48, 0, 0); caption.TextAlignment = TextAlignment.Center;
        wheel.Children.Add(caption);
        return wheel;
    }

    private static System.Windows.Media.Geometry CreateSectorGeometry(double cx, double cy, double radius, double startDegrees, double sweepDegrees)
    {
        double start = startDegrees * Math.PI / 180d;
        double end = (startDegrees + sweepDegrees) * Math.PI / 180d;
        var startPoint = new Point(cx + radius * Math.Cos(start), cy + radius * Math.Sin(start));
        var endPoint = new Point(cx + radius * Math.Cos(end), cy + radius * Math.Sin(end));
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(cx, cy), true, true);
            context.LineTo(startPoint, true, true);
            context.ArcTo(endPoint, new Size(radius, radius), 0, sweepDegrees > 180, SweepDirection.Clockwise, true, true);
            context.LineTo(new Point(cx, cy), true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private void ShowInventory()
    {
        var panel = PagePanel();
        panel.Children.Add(PageHeading("Инвентарь", "Список занимает левую половину, справа — крупный просмотр выбранного предмета."));
        var rows = _game.GetInventory(_currentUser!.Id);

        var layout = new Grid { MinHeight = 500 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions[0].MinWidth = 360;
        layout.ColumnDefinitions[1].MinWidth = 360;

        var left = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        left.Children.Add(TextBlockOf($"ПРЕДМЕТЫ · {rows.Count}", 11, "#70C5FF", FontWeights.Bold));
        var grid = CreateDataGrid<InventoryRow>(rows,
            ("Предмет", "Name", 220), ("Кол-во", "Quantity", 65), ("Стоимость", "GameValue", 90), ("Редкость", "Rarity", 90));
        grid.SelectionMode = DataGridSelectionMode.Extended;
        grid.SelectionUnit = DataGridSelectionUnit.FullRow;
        grid.Height = 470;
        left.Children.Add(grid);
        Grid.SetColumn(left, 0);
        layout.Children.Add(left);

        var preview = new Border
        {
            Background = BrushFrom(_gameMode ? "#182233" : "#FFFFFF"),
            BorderBrush = BrushFrom(_gameMode ? "#2C3A50" : "#E2EBE4"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16),
            Margin = new Thickness(10, 0, 0, 0)
        };
        var previewStack = new StackPanel();
        previewStack.Children.Add(TextBlockOf("ПРЕДПРОСМОТР", 11, "#70C5FF", FontWeights.Bold));
        var artFrame = new Border
        {
            Height = 310,
            Background = BrushFrom(_gameMode ? "#202C40" : "#F0F5F1"),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Margin = new Thickness(0, 10, 0, 14)
        };
        var name = TextBlockOf("Выбери предмет слева", 19, _gameMode ? "#FFFFFF" : "#17352B", FontWeights.Bold);
        var meta = TextBlockOf("Изображение и характеристики появятся здесь.", 11, _gameMode ? "#AEB8CA" : "#738278");
        previewStack.Children.Add(artFrame);
        previewStack.Children.Add(name);
        previewStack.Children.Add(meta);
        preview.Child = previewStack;
        Grid.SetColumn(preview, 1);
        layout.Children.Add(preview);
        panel.Children.Add(layout);

        void UpdatePreview()
        {
            if (grid.SelectedItem is not InventoryRow selected || _store.FindProduct(selected.ProductId) is not Product product)
            {
                artFrame.Child = CreateArtOrPlaceholder("", "ВЫБЕРИ ПРЕДМЕТ", _gameMode ? "#202C40" : "#F0F5F1", "#70C5FF");
                name.Text = T("Выбери предмет слева");
                meta.Text = T("Изображение и характеристики появятся здесь.");
                return;
            }

            artFrame.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "АРТ ПРЕДМЕТА", _gameMode ? "#202C40" : "#F0F5F1", RarityColor(product.Rarity));
            name.Text = T(product.Name);
            meta.Text = T($"{RarityName(product.Rarity)} · {selected.GameValue:N0} FC · Количество: {selected.Quantity}");
        }
        grid.SelectionChanged += (_, _) => UpdatePreview();
        if (grid.Items.Count > 0) grid.SelectedIndex = 0;
        UpdatePreview();

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var sell = ActionButton("Продать выбранные предметы", "#16845B", "#FFFFFF");
        var hint = TextBlockOf("Продажа списывает весь выбранный стек.", 11, _gameMode ? "#AEB8CA" : "#738278");
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(14, 0, 0, 0);
        footer.Children.Add(sell);
        footer.Children.Add(hint);
        panel.Children.Add(footer);
        sell.Click += (_, _) =>
        {
            var selected = grid.SelectedItems.Cast<InventoryRow>().Select(x => x.ProductId).ToList();
            if (selected.Count == 0) { ShowNotice("Выбери предметы для продажи.", true); return; }
            if (MessageBox.Show(this, T("Продать все количество выбранных предметов?"), T("Подтверждение продажи"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var result = _game.SellAllOfSelected(_currentUser!.Id, selected);
            ShowNotice(result.Message, !result.Success);
            RefreshBalance();
            ShowInventory();
        };
        SetContent(panel);
    }

    private void ShowAdmin()
    {
        if (_currentUser?.Role != UserRole.Administrator)
        {
            ShowNotice("Доступ только для администратора.", true);
            Navigate(_gameMode ? "cases" : "catalog");
            return;
        }

        var outer = PagePanel();
        outer.Children.Add(PageHeading(T("Центр управления"), T("Все настройки каталога, кейсов, текста, изображений и аккаунтов собраны в отдельных разделах.")));
        var stats = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        AddStat(stats, "Пользователи", _store.Data.Users.Count.ToString(CultureInfo.InvariantCulture));
        AddStat(stats, "Товары", _store.Data.Products.Count.ToString(CultureInfo.InvariantCulture));
        AddStat(stats, "Аптечки", _store.Data.Cases.Count.ToString(CultureInfo.InvariantCulture));
        AddStat(stats, "Резервы", _store.Data.Reservations.Count.ToString(CultureInfo.InvariantCulture));
        outer.Children.Add(stats);

        var tabs = new TabControl { MinHeight = 620, Background = BrushFrom(_gameMode ? "#131C2B" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#274235"), BorderBrush = BrushFrom(_gameMode ? "#2C3B52" : "#E2EBE4") };
        var tabItems = new[]
        {
            new TabItem { Header = T("Товары"), Content = BuildAdminProductsTab(), Tag = "products" },
            new TabItem { Header = T("Категории"), Content = BuildAdminCategoriesTab(), Tag = "categories" },
            new TabItem { Header = T("Аптечки и награды"), Content = BuildAdminCasesTab(), Tag = "cases" },
            new TabItem { Header = T("Тексты интерфейса"), Content = BuildAdminTextsTab(), Tag = "texts" },
            new TabItem { Header = T("Пользователи"), Content = BuildAdminUsersTab(), Tag = "users" },
            new TabItem { Header = T("Настройки"), Content = BuildAdminSettingsTab(), Tag = "settings" }
        };
        foreach (var tab in tabItems) tabs.Items.Add(tab);
        int selectedTabIndex = Array.FindIndex(tabItems, x => string.Equals((string?)x.Tag, _adminTab, StringComparison.Ordinal));
        tabs.SelectedIndex = selectedTabIndex >= 0 ? selectedTabIndex : 0;
        tabs.SelectionChanged += (_, _) => { if (tabs.SelectedItem is TabItem selected && selected.Tag is string tag) _adminTab = tag; };
        outer.Children.Add(tabs);
        var storage = TextBlockOf($"Локальные данные: {_store.DataFilePath}\nОбложки аптечек: {Path.Combine(_store.ImagesDirectory, "cases")}\nИзображения товаров: {Path.Combine(_store.ImagesDirectory, "products")}", 10, _gameMode ? "#8F9AB0" : "#89968E");
        storage.Margin = new Thickness(0, 10, 0, 0);
        outer.Children.Add(storage);
        SetContent(outer);
    }

    private UIElement BuildAdminProductsTab()
    {
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("РЕДАКТОР ТОВАРОВ", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Выбери товар в таблице, затем загрузи изображение с компьютера. Файл копируется в хранилище приложения автоматически.", 11, _gameMode ? "#9FAFC5" : "#738278"));
        var grid = CreateDataGrid(_store.Data.Products.OrderBy(p => p.Name).Select(p => new AdminProductRow(p.Id, p.Name, p.Category, p.GameValue, p.Stock, p.Rarity, RarityName(p.Rarity), p.IsFictional, p.IsVisible)).ToList(),
            ("Название", "Name", 230), ("Категория", "Category", 190), ("FC", "GameValue", 90), ("Остаток", "Stock", 90), ("Редкость", "RarityDisplay", 110), ("Тип", "Type", 130), ("Видим", "IsVisible", 75));
        grid.Height = 245;
        panel.Children.Add(grid);

        Product? current = null;
        string? pendingImagePath = null;
        var nameBox = AdminInput("Название товара"); nameBox.Width = 280;
        var categoryBox = new ComboBox { Width = 260, Height = 38, IsEditable = true, ItemsSource = _store.Data.Categories.OrderBy(x => x).ToList(), Margin = new Thickness(0, 0, 8, 8) };
        var valueBox = AdminInput("Стоимость FC");
        var stockBox = AdminInput("Остаток");
        var rarityBox = new ComboBox { Width = 170, Height = 38, Margin = new Thickness(0, 0, 8, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        foreach (Rarity rarityValue in Enum.GetValues<Rarity>()) rarityBox.Items.Add(new ComboBoxItem { Content = T(RarityName(rarityValue)), Tag = rarityValue });
        ConfigureComboBoxPalette(rarityBox, _gameMode);
        ConfigureComboBoxPalette(categoryBox, _gameMode);
        var fictionalBox = new CheckBox { Content = T("Коллекционная позиция (может выпадать из аптечек)"), Foreground = BrushFrom(_gameMode ? "#E2E9F5" : "#385246"), Margin = new Thickness(8, 8, 8, 10), VerticalAlignment = VerticalAlignment.Center };
        var visibleBox = new CheckBox { Content = T("Показывать в каталоге"), Foreground = BrushFrom(_gameMode ? "#E2E9F5" : "#385246"), Margin = new Thickness(8, 8, 8, 10), VerticalAlignment = VerticalAlignment.Center };
        var tagsBox = new TextBox { Height = 48, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        var descriptionBox = new TextBox { Height = 72, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(9), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        var instructionBox = new TextBox { Height = 82, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(9), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        var imagePathLabel = TextBlockOf("Изображение не выбрано", 10, _gameMode ? "#9FAFC5" : "#738278");
        var productPreview = new Border { Width = 160, Height = 110, Background = BrushFrom(_gameMode ? "#1B2638" : "#EAF2ED"), BorderBrush = BrushFrom(_gameMode ? "#3A4B65" : "#DCE7E0"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 10, 8), ClipToBounds = true };
        productPreview.Child = CreateArtOrPlaceholder("", "ПРЕДПРОСМОТР", _gameMode ? "#1B2638" : "#EAF2ED", _gameMode ? "#8EBCE6" : "#16845B");
        var form = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        form.Children.Add(TextBlockOf("Название и категория", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold));
        var firstRow = new WrapPanel(); firstRow.Children.Add(nameBox); firstRow.Children.Add(categoryBox); form.Children.Add(firstRow);
        form.Children.Add(TextBlockOf("Описание", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); form.Children.Add(descriptionBox);
        form.Children.Add(TextBlockOf("Текст инструкции / дополнительная информация", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); form.Children.Add(instructionBox);
        form.Children.Add(TextBlockOf("Теги поиска через запятую", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); form.Children.Add(tagsBox);
        var options = new WrapPanel(); options.Children.Add(valueBox); options.Children.Add(stockBox); options.Children.Add(rarityBox); options.Children.Add(fictionalBox); options.Children.Add(visibleBox); form.Children.Add(options);
        var buttons = new WrapPanel();
        var newButton = SecondaryButton("Новый товар");
        var imageButton = SecondaryButton("Загрузить изображение…");
        var saveButton = ActionButton("Сохранить товар", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF");
        var deleteButton = ActionButton("Удалить товар", "#A33E4B", "#FFFFFF");
        foreach (var button in new[] { newButton, imageButton, saveButton, deleteButton }) button.Margin = new Thickness(0, 0, 8, 8);
        buttons.Children.Add(newButton); buttons.Children.Add(imageButton); buttons.Children.Add(saveButton); buttons.Children.Add(deleteButton); form.Children.Add(buttons);
        var previewRow = new StackPanel { Orientation = Orientation.Horizontal }; previewRow.Children.Add(productPreview); previewRow.Children.Add(imagePathLabel); previewRow.VerticalAlignment = VerticalAlignment.Center; form.Children.Add(previewRow);
        panel.Children.Add(form);

        void LoadProduct(Product product)
        {
            current = product; pendingImagePath = product.ImagePath;
            nameBox.Text = product.Name; categoryBox.Text = product.Category;
            descriptionBox.Text = product.Description; instructionBox.Text = product.Instruction; tagsBox.Text = string.Join(", ", product.SearchTags);
            valueBox.Text = product.GameValue.ToString(CultureInfo.InvariantCulture); stockBox.Text = product.Stock.ToString(CultureInfo.InvariantCulture);
            rarityBox.SelectedItem = rarityBox.Items.OfType<ComboBoxItem>().FirstOrDefault(item => item.Tag is Rarity value && value == product.Rarity); fictionalBox.IsChecked = product.IsFictional; visibleBox.IsChecked = product.IsVisible;
            imagePathLabel.Text = T(string.IsNullOrWhiteSpace(product.ImagePath) ? "Изображение: заглушка" : $"Изображение: {Path.GetFileName(product.ImagePath)}");
            productPreview.Child = CreateArtOrPlaceholder(ProductAssetPath(product), "ПРЕДПРОСМОТР", _gameMode ? "#1B2638" : "#EAF2ED", _gameMode ? "#8EBCE6" : "#16845B");
        }
        void ClearForm()
        {
            current = null; pendingImagePath = null; nameBox.Clear(); categoryBox.Text = T("Коллекционные позиции"); descriptionBox.Clear(); instructionBox.Clear(); tagsBox.Clear();
            valueBox.Text = "500"; stockBox.Text = "0"; rarityBox.SelectedItem = rarityBox.Items.OfType<ComboBoxItem>().FirstOrDefault(item => item.Tag is Rarity value && value == Rarity.Common); fictionalBox.IsChecked = true; visibleBox.IsChecked = true; imagePathLabel.Text = T("Изображение не выбрано — будет заглушка"); productPreview.Child = CreateArtOrPlaceholder("", "ПРЕДПРОСМОТР", _gameMode ? "#1B2638" : "#EAF2ED", _gameMode ? "#8EBCE6" : "#16845B"); grid.SelectedItem = null;
        }
        grid.SelectionChanged += (_, _) => { if (grid.SelectedItem is AdminProductRow row && _store.FindProduct(row.ProductId) is Product product) LoadProduct(product); };
        newButton.Click += (_, _) => ClearForm();
        imageButton.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Title = T("Выбери изображение товара"), Filter = T("Изображения") + "|*.png;*.jpg;*.jpeg;*.bmp", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                pendingImagePath = _imageAssets.Import(dialog.FileName, "products");
                if (current is not null && _store.Data.Products.Contains(current))
                {
                    current.ImagePath = pendingImagePath;
                    _store.Save();
                }
                imagePathLabel.Text = T($"Изображение сохранено: {Path.GetFileName(pendingImagePath)}");
                productPreview.Child = CreateArtOrPlaceholder(pendingImagePath, "ПРЕДПРОСМОТР", _gameMode ? "#1B2638" : "#EAF2ED", _gameMode ? "#8EBCE6" : "#16845B");
            }
            catch (Exception ex) { ShowNotice(ex.Message, true); }
        };
        saveButton.Click += (_, _) =>
        {
            string name = nameBox.Text.Trim(); string category = categoryBox.Text.Trim();
            if (name.Length is < 1 or > 100 || category.Length is < 2 or > 80 ||
                !decimal.TryParse(valueBox.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) || value <= 0 || value > 1_000_000m ||
                !int.TryParse(stockBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stock) || stock < 0 || stock > 1_000_000 || rarityBox.SelectedItem is not ComboBoxItem rarityItem || rarityItem.Tag is not Rarity rarity)
            { ShowNotice("Проверь поля: название 1–100 символов, категория 2–80, стоимость 0,01–1 000 000 FC, остаток 0–1 000 000.", true); return; }
            current ??= new Product { Id = "custom-" + Guid.NewGuid().ToString("N") };
            var previous = new Product
            {
                Id = current?.Id ?? "", Name = current?.Name ?? "", Category = current?.Category ?? "",
                Description = current?.Description ?? "", Instruction = current?.Instruction ?? "", GameValue = current?.GameValue ?? 500,
                Stock = current?.Stock ?? 0, Rarity = current?.Rarity ?? Rarity.Common, IsFictional = current?.IsFictional ?? true, IsVisible = current?.IsVisible ?? true,
                ImagePath = current?.ImagePath ?? "", SearchTags = current?.SearchTags?.ToList() ?? []
            };
            bool exists = _store.Data.Products.Contains(current);
            bool newFictional = fictionalBox.IsChecked == true;
            if (exists && current.IsFictional && !newFictional && (_store.Data.Cases.Any(c => c.Rewards.Any(r => r.ProductId == current.Id)) || _store.Data.Inventory.Any(i => i.ProductId == current.Id)))
            { ShowNotice("Нельзя сделать предмет реальным препаратом, пока он используется в кейсах или игровых инвентарях.", true); return; }
            current.Name = name; current.Category = category; current.Description = descriptionBox.Text.Trim(); current.Instruction = instructionBox.Text.Trim();
            current.GameValue = value; current.Stock = stock; current.Rarity = rarity; current.IsFictional = newFictional; current.IsVisible = visibleBox.IsChecked == true; current.ImagePath = pendingImagePath ?? current.ImagePath;
            current.SearchTags = tagsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).Take(50).ToList();
            if (!exists) _store.Data.Products.Add(current);
            var issues = DataIntegrityChecker.Validate(_store.Data);
            if (issues.Count > 0)
            {
                if (!exists) _store.Data.Products.Remove(current);
                else
                {
                    current.Name = previous.Name; current.Category = previous.Category; current.Description = previous.Description; current.Instruction = previous.Instruction;
                    current.GameValue = previous.GameValue; current.Stock = previous.Stock; current.Rarity = previous.Rarity; current.IsFictional = previous.IsFictional; current.IsVisible = previous.IsVisible; current.ImagePath = previous.ImagePath; current.SearchTags = previous.SearchTags;
                }
                ShowNotice("Изменения не сохранены: " + string.Join("; ", issues), true); return;
            }
            if (!_store.Data.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)) _store.Data.Categories.Add(category);
            _store.Save(); ShowNotice("Товар сохранён. Все экраны будут использовать обновлённые поля.", false); _adminTab = "products"; ShowAdmin();
        };
        deleteButton.Click += (_, _) =>
        {
            if (current is null || !_store.Data.Products.Contains(current)) { ShowNotice("Сначала выбери сохранённый товар.", true); return; }
            bool referenced = _store.Data.Inventory.Any(x => x.ProductId == current.Id) || _store.Data.Cases.Any(c => c.Rewards.Any(r => r.ProductId == current.Id)) || _store.Data.Reservations.Any(r => r.ProductId == current.Id);
            if (referenced) { ShowNotice("Нельзя удалить товар, который уже есть в инвентарях, кейсах или резервированиях. Сначала убери все связи.", true); return; }
            if (MessageBox.Show(this, T($"Удалить товар «{current.Name}»?"), T("Удаление товара"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            _store.Data.Products.Remove(current); _store.Save(); ShowNotice("Товар удалён.", false); ShowAdmin();
        };
        if (grid.Items.Count > 0) grid.SelectedIndex = 0; else ClearForm();
        return panel;
    }

    private UIElement BuildAdminCategoriesTab()
    {
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("КАТЕГОРИИ КАТАЛОГА", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Категории можно создавать, переименовывать и удалять. Переименование обновляет все товары в категории.", 11, _gameMode ? "#9FAFC5" : "#738278"));
        var list = new ListBox { Height = 330, Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31"), BorderBrush = BrushFrom(_gameMode ? "#34445E" : "#DCE7E0"), ItemsSource = _store.Data.Categories.OrderBy(x => x).ToList() };
        panel.Children.Add(list);
        var name = new TextBox { Width = 320, Height = 40, Padding = new Thickness(9), Margin = new Thickness(0, 12, 0, 10), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#FFFFFF" : "#263B31") };
        panel.Children.Add(name);
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is string value) name.Text = value; };
        var buttons = new WrapPanel();
        var add = ActionButton("Добавить категорию", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF");
        var rename = SecondaryButton("Переименовать выбранную");
        var delete = ActionButton("Удалить пустую категорию", "#A33E4B", "#FFFFFF");
        buttons.Children.Add(add); buttons.Children.Add(rename); buttons.Children.Add(delete); panel.Children.Add(buttons);
        add.Click += (_, _) =>
        {
            string value = name.Text.Trim();
            if (value.Length is < 2 or > 80 || _store.Data.Categories.Contains(value, StringComparer.OrdinalIgnoreCase)) { ShowNotice("Укажи уникальное название категории длиной 2–80 символов.", true); return; }
            _store.Data.Categories.Add(value); _store.Save(); ShowAdmin();
        };
        rename.Click += (_, _) =>
        {
            if (list.SelectedItem is not string oldValue) { ShowNotice("Выбери категорию.", true); return; }
            string newValue = name.Text.Trim();
            if (newValue.Length is < 2 or > 80 || _store.Data.Categories.Any(x => !string.Equals(x, oldValue, StringComparison.OrdinalIgnoreCase) && string.Equals(x, newValue, StringComparison.OrdinalIgnoreCase))) { ShowNotice("Новое название пустое или уже используется.", true); return; }
            foreach (var product in _store.Data.Products.Where(p => string.Equals(p.Category, oldValue, StringComparison.OrdinalIgnoreCase))) product.Category = newValue;
            int index = _store.Data.Categories.FindIndex(x => string.Equals(x, oldValue, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) _store.Data.Categories[index] = newValue;
            _store.Save(); ShowNotice("Категория переименована у всех товаров.", false); ShowAdmin();
        };
        delete.Click += (_, _) =>
        {
            if (list.SelectedItem is not string value) { ShowNotice("Выбери категорию.", true); return; }
            if (_store.Data.Products.Any(p => string.Equals(p.Category, value, StringComparison.OrdinalIgnoreCase))) { ShowNotice("Категория используется товарами. Сначала перенеси эти товары в другую категорию.", true); return; }
            _store.Data.Categories.RemoveAll(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase)); _store.Save(); ShowAdmin();
        };
        return panel;
    }

    private UIElement BuildAdminCasesTab()
    {
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("РЕДАКТОР АПТЕЧЕК И СОСТАВА", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Выбери аптечку в таблице, чтобы загрузить её обложку и изменить состав. Картинка копируется в хранилище приложения сразу после выбора файла.", 11, _gameMode ? "#9FAFC5" : "#738278"));
        var casesGrid = CreateDataGrid(_store.Data.Cases.OrderBy(c => c.Name).Select(c => new AdminCaseRow(c.Id, c.Name, c.Price, c.IsActive, c.Rewards.Count)).ToList(), ("Название", "Name", 260), ("Цена FC", "Price", 90), ("Активна", "Active", 90), ("Наград", "RewardCount", 90));
        casesGrid.Height = 190; panel.Children.Add(casesGrid);
        CaseDefinition? current = null;
        string? pendingImagePath = null;
        var name = AdminInput("Название аптечки"); name.Width = 280;
        var price = AdminInput("Цена FC");
        var accent = AdminInput("Цвет #HEX"); accent.Width = 125;
        var description = new TextBox { Height = 58, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        var active = new CheckBox { Content = T("Доступна в каталоге аптечек"), Foreground = BrushFrom(_gameMode ? "#E2E9F5" : "#385246"), Margin = new Thickness(8, 8, 8, 10) };
        var artLabel = TextBlockOf("Изображение кейса: заглушка", 10, _gameMode ? "#9FAFC5" : "#738278");
        var casePreview = new Border { Width = 180, Height = 110, Background = BrushFrom("#202C40"), BorderBrush = BrushFrom(_gameMode ? "#3A4B65" : "#DCE7E0"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 10, 8), ClipToBounds = true };
        casePreview.Child = CreateArtOrPlaceholder("", "ОБЛОЖКА", "#202C40", "#65BFFF");
        var caseForm = new StackPanel { Margin = new Thickness(0, 12, 0, 8) };
        var topRow = new WrapPanel(); topRow.Children.Add(name); topRow.Children.Add(price); topRow.Children.Add(accent); topRow.Children.Add(active); caseForm.Children.Add(topRow);
        caseForm.Children.Add(TextBlockOf("Описание кейса", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); caseForm.Children.Add(description);
        var caseButtons = new WrapPanel();
        var addCase = SecondaryButton("Создать аптечку"); var upload = SecondaryButton("Загрузить обложку…"); var saveCase = ActionButton("Сохранить аптечку", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF"); var deleteCase = ActionButton("Удалить аптечку", "#A33E4B", "#FFFFFF");
        caseButtons.Children.Add(addCase); caseButtons.Children.Add(upload); caseButtons.Children.Add(saveCase); caseButtons.Children.Add(deleteCase); caseForm.Children.Add(caseButtons);
        var casePreviewRow = new StackPanel { Orientation = Orientation.Horizontal }; casePreviewRow.Children.Add(casePreview); casePreviewRow.Children.Add(artLabel); caseForm.Children.Add(casePreviewRow);
        panel.Children.Add(caseForm);

        panel.Children.Add(TextBlockOf("СОДЕРЖИМОЕ ВЫБРАННОЙ АПТЕЧКИ", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        var rewardsGrid = CreateDataGrid(Array.Empty<AdminRewardRow>(), ("Предмет", "Name", 250), ("Вес", "Weight", 90), ("Шанс %", "Chance", 90), ("Стоимость", "Value", 100));
        rewardsGrid.Height = 190; panel.Children.Add(rewardsGrid);
        var addRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        var productPicker = new ComboBox { Width = 270, Height = 38, DisplayMemberPath = "Name", Background = BrushFrom(_gameMode ? "#26364D" : "#F1F6F3"), Foreground = BrushFrom(_gameMode ? "#F4F7FC" : "#1E352B"), Margin = new Thickness(0, 0, 8, 0) };
        ConfigureComboBoxPalette(productPicker, _gameMode);
        var weight = AdminInput("Вес / 10000");
        weight.Text = "1000";
        var addReward = ActionButton("Добавить награду", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF");
        var setWeight = SecondaryButton("Применить вес");
        var removeReward = ActionButton("Убрать награду", "#A33E4B", "#FFFFFF");
        addRow.Children.Add(productPicker); addRow.Children.Add(weight); addRow.Children.Add(addReward); addRow.Children.Add(setWeight); addRow.Children.Add(removeReward); panel.Children.Add(addRow);
        var oddsHint = TextBlockOf("Вес 10000 = 100%. Например, 2500 = 25%. Изменение веса одной награды компенсируется за счёт другой.", 10, _gameMode ? "#9FAFC5" : "#738278"); panel.Children.Add(oddsHint);

        void RefreshRewards()
        {
            if (current is null) { rewardsGrid.ItemsSource = Array.Empty<AdminRewardRow>(); productPicker.ItemsSource = Array.Empty<Product>(); return; }
            rewardsGrid.ItemsSource = current.Rewards.Select(r => _store.FindProduct(r.ProductId)).Where(p => p is not null)
                .Select(p => new AdminRewardRow(p!.Id, p.Name, current.Rewards.First(r => r.ProductId == p.Id).Weight, RarityName(p.Rarity), p.GameValue, current.Rewards.First(r => r.ProductId == p.Id).Weight / 100d)).ToList();
            productPicker.ItemsSource = _store.Data.Products.Where(p => p.IsFictional && current.Rewards.All(r => r.ProductId != p.Id)).OrderBy(p => p.Name).ToList();
        }
        void LoadCase(CaseDefinition definition)
        {
            current = definition; pendingImagePath = definition.ImagePath;
            name.Text = definition.Name; price.Text = definition.Price.ToString(CultureInfo.InvariantCulture); accent.Text = definition.Accent; description.Text = definition.Description; active.IsChecked = definition.IsActive;
            artLabel.Text = T(string.IsNullOrWhiteSpace(definition.ImagePath) ? "Изображение: заглушка" : $"Обложка: {Path.GetFileName(definition.ImagePath)}");
            casePreview.Child = CreateArtOrPlaceholder(definition.ImagePath, "ОБЛОЖКА", "#202C40", definition.Accent);
            RefreshRewards();
        }
        casesGrid.SelectionChanged += (_, _) => { if (casesGrid.SelectedItem is AdminCaseRow row && _store.FindCase(row.CaseId) is CaseDefinition definition) LoadCase(definition); };
        rewardsGrid.SelectionChanged += (_, _) => { if (rewardsGrid.SelectedItem is AdminRewardRow row) weight.Text = row.Weight.ToString(CultureInfo.InvariantCulture); };
        addCase.Click += (_, _) =>
        {
            if (_store.Data.Cases.Count >= 10) { ShowNotice("В проекте предусмотрено не более 10 аптечек.", true); return; }
            var first = _store.Data.Products.FirstOrDefault(p => p.IsFictional);
            if (first is null) { ShowNotice("Сначала добавь коллекционную позицию.", true); return; }
            var created = new CaseDefinition { Id = "custom-case-" + Guid.NewGuid().ToString("N"), Name = "Новая аптечка", Description = "Описание новой аптечки.", Accent = "#55A9F5", Price = 600, IsActive = true, Rewards = [new CaseReward { ProductId = first.Id, Weight = 10000 }] };
            _store.Data.Cases.Add(created); _store.Save(); _adminTab = "cases"; ShowAdmin();
        };
        upload.Click += (_, _) =>
        {
            if (current is null) { ShowNotice("Сначала выбери аптечку.", true); return; }
            var dialog = new OpenFileDialog { Title = T("Выбери обложку аптечки"), Filter = T("Изображения") + "|*.png;*.jpg;*.jpeg;*.bmp", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                pendingImagePath = _imageAssets.Import(dialog.FileName, "cases");
                current.ImagePath = pendingImagePath;
                _store.Save();
                artLabel.Text = T($"Обложка сохранена: {Path.GetFileName(pendingImagePath)}");
                casePreview.Child = CreateArtOrPlaceholder(pendingImagePath, "ОБЛОЖКА", "#202C40", current.Accent);
            }
            catch (Exception ex) { ShowNotice(ex.Message, true); }
        };
        saveCase.Click += (_, _) =>
        {
            if (current is null) { ShowNotice("Выбери аптечку или создай новую.", true); return; }
            if (name.Text.Trim().Length is < 2 or > 80 || !int.TryParse(price.Text, out int cost) || cost is < 1 or > 1_000_000)
            { ShowNotice("Название 2–80 символов, цена 1–1 000 000 FC.", true); return; }
            try { _ = ColorConverter.ConvertFromString(accent.Text.Trim()); }
            catch { ShowNotice("Цвет должен быть в формате #RRGGBB или именованным цветом.", true); return; }
            current.Name = name.Text.Trim(); current.Price = cost; current.Accent = accent.Text.Trim(); current.Description = description.Text.Trim(); current.IsActive = active.IsChecked == true; current.ImagePath = pendingImagePath ?? current.ImagePath;
            var issues = DataIntegrityChecker.Validate(_store.Data);
            if (issues.Count > 0) { ShowNotice("Сначала исправь состав: " + string.Join("; ", issues), true); return; }
            _store.Save(); ShowNotice("Настройки аптечки сохранены.", false); ShowAdmin();
        };
        deleteCase.Click += (_, _) =>
        {
            if (current is null) { ShowNotice("Выбери аптечку.", true); return; }
            if (MessageBox.Show(this, T($"Удалить аптечку «{current.Name}»?"), T("Удаление аптечки"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            _store.Data.Cases.Remove(current); _store.Save(); ShowAdmin();
        };
        addReward.Click += (_, _) =>
        {
            if (current is null || productPicker.SelectedItem is not Product product) { ShowNotice("Выбери аптечку и коллекционную позицию.", true); return; }
            if (current.Rewards.Any(r => r.ProductId == product.Id)) { ShowNotice("Этот предмет уже есть в аптечке.", true); return; }
            int requested = current.Rewards.Count == 0 ? 10000 : (int.TryParse(weight.Text, out int parsed) ? parsed : 1000);
            if ((requested < 1 || requested > 9999) && current.Rewards.Count > 0) { ShowNotice("Вес новой награды должен быть от 1 до 9999.", true); return; }
            if (current.Rewards.Count == 0) current.Rewards.Add(new CaseReward { ProductId = product.Id, Weight = 10000 });
            else
            {
                var donor = current.Rewards.OrderByDescending(r => r.Weight).First();
                if (donor.Weight <= requested) { ShowNotice("У существующих наград недостаточно веса для перераспределения.", true); return; }
                donor.Weight -= requested; current.Rewards.Add(new CaseReward { ProductId = product.Id, Weight = requested });
            }
            _store.Save(); RefreshRewards();
        };
        setWeight.Click += (_, _) =>
        {
            if (current is null || rewardsGrid.SelectedItem is not AdminRewardRow row || !int.TryParse(weight.Text, out int requested) || requested is < 1 or > 9999)
            { ShowNotice("Выбери награду и задай вес от 1 до 9999.", true); return; }
            var reward = current.Rewards.First(r => r.ProductId == row.ProductId);
            var donor = current.Rewards.Where(r => r.ProductId != row.ProductId).OrderByDescending(r => r.Weight).FirstOrDefault();
            if (donor is null) { if (requested != 10000) { ShowNotice("У единственной награды вес всегда равен 10000.", true); return; } }
            else
            {
                int delta = requested - reward.Weight;
                if (donor.Weight - delta < 1) { ShowNotice("Другой награде не хватает веса для компенсации.", true); return; }
                donor.Weight -= delta;
            }
            reward.Weight = requested;
            _store.Save(); RefreshRewards();
        };
        removeReward.Click += (_, _) =>
        {
            if (current is null || rewardsGrid.SelectedItem is not AdminRewardRow row) { ShowNotice("Выбери награду для удаления.", true); return; }
            var reward = current.Rewards.First(r => r.ProductId == row.ProductId);
            var receiver = current.Rewards.FirstOrDefault(r => r.ProductId != row.ProductId);
            if (receiver is null) { ShowNotice("Нельзя удалить единственную награду. Добавь другую сначала.", true); return; }
            receiver.Weight += reward.Weight; current.Rewards.Remove(reward); _store.Save(); RefreshRewards();
        };
        if (casesGrid.Items.Count > 0) casesGrid.SelectedIndex = 0;
        return panel;
    }

    private UIElement BuildAdminTextsTab()
    {
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("РЕДАКТОР ТЕКСТОВ ИНТЕРФЕЙСА", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Тексты, созданные через общие элементы интерфейса, можно переопределить здесь. Ключ — исходная надпись, значение — то, что увидит пользователь. Описания товаров и аптечек редактируются в их разделах.", 11, _gameMode ? "#9FAFC5" : "#738278"));
        string[] builtIn =
        [
            "Фарм-Плюс 24",
            "ФАРМ-ПЛЮС 24",
            "ВЫЙТИ",
            "Каталог препаратов",
            "Мои резервирования",
            "Очередь резервов",
            "Панель администратора",
            "СЕРВИС",
            "F1 — помощь\nF5 — обновить экран\nCtrl+F — поиск\nEsc — назад к каталогу",
            "Аптечки",
            "Апгрейдер здоровья",
            "Инвентарь",
            "Администрирование",
            "ИГРОВАЯ ЭКОНОМИКА",
            "Коины начисляются за достижения. Выпавшие предметы можно хранить, продавать или использовать в апгрейдере.",
            "Выбери кейс, посмотри содержимое и открой его за Фарма Коины.",
            "Выбери предметы из инвентаря и цель. Круг показывает шанс, стрелка прокручивается к результату.",
            "Центр управления",
            "Все настройки каталога, кейсов, текста, изображений и аккаунтов собраны в отдельных разделах.",
            "Товары",
            "Категории",
            "Аптечки и награды",
            "Тексты интерфейса",
            "Пользователи",
            "Коллекционная позиция (может выпадать из аптечек)",
            "Доступна в каталоге аптечек",
            "Фарм-Плюс 24 · внимание",
            "АПТЕЧНЫЙ ТЕРМИНАЛ",
            "Здоровье начинается с понятного выбора.",
            "Подберите нужную позицию, ознакомьтесь с информацией и оформите резервирование.",
            "АПТЕЧНЫЙ СЕРВИС",
            "Логин",
            "Отображаемое имя",
            "Пароль",
            "Повтори пароль",
            "ДЕМО-ДОСТУП",
            "Администратор: admin / PharmPlus24!",
            "Фармацевт: pharmacist / PharmPlus24!",
            "Новый аккаунт получает стартовый баланс, заданный администратором. Роль покупателя назначается автоматически.",
            "✦",
            "Найти",
            "Сбросить",
            "Поиск по симптомам помогает сориентироваться в каталоге, но не подбирает лечение и не назначает препараты. Перед применением изучите официальную инструкцию и проконсультируйтесь с врачом или фармацевтом.",
            "Введите название и нажмите «Найти».",
            "Выбери позицию в списке",
            "Категория и наличие появятся здесь.",
            "Цена: не задана",
            "Инструкция / описание",
            "Зарезервировать",
            "Срок резерва, мин:",
            "Отменить выбранный резерв",
            "Подтвердить выдачу",
            "Отменить резерв",
            "Этот слот можно заполнить в панели администратора.",
            "СКОРО",
            "ЛЕНТА ВЫПАДЕНИЙ",
            "ПОСЛЕДНИЕ НАХОДКИ · ЛЕНТА СОБЫТИЙ",
            "←  К списку аптечек",
            "ОТКРЫТИЕ КЕЙСА",
            "РУЛЕТКА ГОТОВА К ЗАПУСКУ",
            "Выбери количество и нажми «Открыть».",
            "ОТКРЫТЬ АПТЕЧКУ",
            "РЕЗУЛЬТАТЫ ОТКРЫТИЯ",
            "СОДЕРЖИМОЕ АПТЕЧКИ",
            "Шанс = стоимость ставки / стоимость цели × 65%. Коэффициент сложности одинаково применяется к показателю и результату. Итог фиксируется до вращения.",
            "1. ТВОЯ СТАВКА",
            "Выбери несколько карточек · списывается по 1 экземпляру каждого предмета",
            "Ставка: 0 FC",
            "ШАНС УСПЕХА",
            "Множитель: —",
            "Выбери ставку и цель",
            "КРУТИТЬ АПГРЕЙД",
            "2. ЖЕЛАЕМЫЙ ПРЕДМЕТ",
            "Выбери карточку с нужной стоимостью",
            "Цель: не выбрана",
            "ШАНС",
            "Продать выбранные предметы",
            "Продажа списывает весь выбранный стек.",
            "РЕДАКТОР ТОВАРОВ",
            "Можно менять название, описание, категорию, инструкцию, стоимость, остаток, редкость, тип и изображение. Новые поля сохраняются локально.",
            "Изображение не выбрано",
            "Название и категория",
            "Описание",
            "Текст инструкции / дополнительная информация",
            "Новый товар",
            "Загрузить изображение…",
            "Сохранить товар",
            "Удалить товар",
            "КАТЕГОРИИ КАТАЛОГА",
            "Категории можно создавать, переименовывать и удалять. Переименование обновляет все товары в категории.",
            "Добавить категорию",
            "Переименовать выбранную",
            "Удалить пустую категорию",
            "РЕДАКТОР АПТЕЧЕК И СОСТАВА",
            "Можно создавать и удалять кейсы, менять название, описание, цену, цвет, изображение, видимость и любые предметы с вероятностями. Сумма шансов автоматически поддерживается на 100%.",
            "Изображение кейса: заглушка",
            "Описание кейса",
            "Создать аптечку",
            "Загрузить обложку…",
            "Сохранить аптечку",
            "Удалить аптечку",
            "СОДЕРЖИМОЕ ВЫБРАННОЙ АПТЕЧКИ",
            "Добавить награду",
            "Применить вес",
            "Убрать награду",
            "Вес 10000 = 100%. Например, 2500 = 25%. Изменение веса одной награды компенсируется за счёт другой.",
            "РЕДАКТОР ТЕКСТОВ ИНТЕРФЕЙСА",
            "Тексты, созданные через общие элементы интерфейса, можно переопределить здесь. Ключ — исходная надпись, значение — то, что увидит пользователь. Описания товаров и аптечек редактируются в их разделах.",
            "Исходный текст / ключ",
            "Новый текст",
            "Сохранить перевод",
            "Сбросить к исходному",
            "Обновить интерфейс",
            "УПРАВЛЕНИЕ АККАУНТАМИ",
            "Можно менять логин, имя, роль, баланс и пароль. Удаление аккаунта удаляет его личный инвентарь и резервы, но не трогает товары и общую статистику кейсов.",
            "Сохранить аккаунт",
            "Удалить аккаунт"
        ];
        builtIn = builtIn.Concat(new[]
        {
            TextDocumentService.Load("Content/terminal-help.txt"),
            TextDocumentService.Load("Content/safe-catalog-rules.txt")
        }).ToArray();
        string[] discovered =
        [
            "АРТ ПРЕДМЕТА",
            "ОПЕРАЦИЯ ЗАВЕРШЕНА",
            "Создать аккаунт",
            "Настройки",
            "ОБЩИЕ НАСТРОЙКИ И ЭКОНОМИКА",
            "Параметры применяются к новым аккаунтам, продаже предметов, достижениям и резервированию. Существующие балансы и уже созданные резервы не переписываются.",
            "Стартовый баланс FC",
            "Возврат при продаже, %",
            "Минимум резерва, мин",
            "Максимум резерва, мин",
            "Бонус за 1 кейс, FC",
            "Бонус за 5 кейсов, FC",
            "Бонус за 10 кейсов, FC",
            "Бонус за первый апгрейд, FC",
            "Бонус за первую продажу, FC",
            "Ограничения: стартовый баланс 0–1 млрд FC; процент продажи 1–100%; срок резерва 1–10080 минут (не более 7 дней); каждый бонус 0–1 000 000 FC.",
            "Сохранить настройки",
            "Проверь настройки: допустимые пределы указаны над кнопкой сохранения.",
            "Настройки сохранены. Новые значения применяются к следующим операциям и новым аккаунтам.",
            "Коллекционные позиции",
            "Операция завершена",
            "ФАРМ-ПЛЮС 24",
            "АПТЕЧНЫЙ ТЕРМИНАЛ",
            "Здоровье начинается с понятного выбора.",
            "Подберите нужную позицию, ознакомьтесь с информацией и оформите резервирование.",
            "Логин",
            "Отображаемое имя",
            "Пароль",
            "Повтори пароль",
            "Пароли не совпадают.",
            "Неверный логин или пароль.",
            "ДЕМО-ДОСТУП",
            "Администратор: admin / PharmPlus24!",
            "Фармацевт: pharmacist / PharmPlus24!",
            "Новый аккаунт получает стартовый баланс, заданный администратором. Роль покупателя назначается автоматически.",
            "Фарм-Плюс 24",
            "✦",
            "ВЫЙТИ",
            "Каталог препаратов",
            "Мои резервирования",
            "Очередь резервов",
            "Панель администратора",
            "СЕРВИС",
            "F1 — помощь\nF5 — обновить экран\nCtrl+F — поиск\nEsc — назад к каталогу",
            "Аптечки",
            "Апгрейдер здоровья",
            "Инвентарь",
            "Администрирование",
            "ИГРОВАЯ ЭКОНОМИКА",
            "Коины начисляются за достижения. Выпавшие предметы можно хранить, продавать или использовать в апгрейдере.",
            "Найти",
            "Сбросить",
            "Поиск по симптомам помогает сориентироваться в каталоге, но не подбирает лечение и не назначает препараты. Перед применением изучите официальную инструкцию и проконсультируйтесь с врачом или фармацевтом.",
            "Введите название и нажмите «Найти».",
            "Выбери позицию в списке",
            "Категория и наличие появятся здесь.",
            "Цена: не задана",
            "Инструкция / описание",
            "Зарезервировать",
            "Срок резерва, мин:",
            "Сначала выбери позицию в каталоге.",
            "Укажи срок от 1 до 10080 минут (не более 7 дней).",
            "Отменить выбранный резерв",
            "Выбери резерв.",
            "Подтвердить выдачу",
            "Отменить резерв",
            "Выбери кейс, посмотри содержимое и открой его за Фарма Коины.",
            "Этот слот можно заполнить в панели администратора.",
            "СКОРО",
            "ЛЕНТА ВЫПАДЕНИЙ",
            "ПОСЛЕДНИЕ НАХОДКИ · ЛЕНТА СОБЫТИЙ",
            "←  К списку аптечек",
            "ОТКРЫТИЕ КЕЙСА",
            "РУЛЕТКА ГОТОВА К ЗАПУСКУ",
            "Выбери количество и нажми «Открыть».",
            "ОТКРЫТЬ АПТЕЧКУ",
            "РЕЗУЛЬТАТЫ ОТКРЫТИЯ",
            "Открытие завершено. Выпавшие предметы находятся в инвентаре.",
            "СОДЕРЖИМОЕ АПТЕЧКИ",
            "Выбери предметы из инвентаря и цель. Круг показывает шанс, стрелка прокручивается к результату.",
            "Шанс = стоимость ставки / стоимость цели × 65%. Коэффициент сложности одинаково применяется к показателю и результату. Итог фиксируется до вращения.",
            "1. ТВОЯ СТАВКА",
            "Выбери несколько карточек · списывается по 1 экземпляру каждого предмета",
            "Ставка: 0 FC",
            "ШАНС УСПЕХА",
            "Множитель: —",
            "Выбери ставку и цель",
            "КРУТИТЬ АПГРЕЙД",
            "2. ЖЕЛАЕМЫЙ ПРЕДМЕТ",
            "Выбери карточку с нужной стоимостью",
            "Цель: не выбрана",
            "Выбери ставку и желаемый предмет.",
            "ШАНС",
            "Продать выбранные предметы",
            "Продажа списывает весь выбранный стек.",
            "Выбери предметы для продажи.",
            "Доступ только для администратора.",
            "Центр управления",
            "Все настройки каталога, кейсов, текста, изображений и аккаунтов собраны в отдельных разделах.",
            "Товары",
            "Категории",
            "Аптечки и награды",
            "Тексты интерфейса",
            "Пользователи",
            "РЕДАКТОР ТОВАРОВ",
            "Можно менять название, описание, категорию, инструкцию, стоимость, остаток, редкость, тип и изображение. Новые поля сохраняются локально.",
            "Коллекционная позиция (может выпадать из аптечек)",
            "Показывать в каталоге",
            "Изображение не выбрано",
            "Название и категория",
            "Описание",
            "Текст инструкции / дополнительная информация",
            "Теги поиска через запятую",
            "Новый товар",
            "Загрузить изображение…",
            "Сохранить товар",
            "Удалить товар",
            "Проверь поля: название 1–100 символов, категория 2–80, стоимость 0,01–1 000 000 FC, остаток 0–1 000 000.",
            "Нельзя сделать предмет реальным препаратом, пока он используется в кейсах или игровых инвентарях.",
            "Изменения не сохранены: ",
            "Товар сохранён. Все экраны будут использовать обновлённые поля.",
            "Сначала выбери сохранённый товар.",
            "Нельзя удалить товар, который уже есть в инвентарях, кейсах или резервированиях. Сначала убери все связи.",
            "Товар удалён.",
            "КАТЕГОРИИ КАТАЛОГА",
            "Категории можно создавать, переименовывать и удалять. Переименование обновляет все товары в категории.",
            "Добавить категорию",
            "Переименовать выбранную",
            "Удалить пустую категорию",
            "Укажи уникальное название категории длиной 2–80 символов.",
            "Выбери категорию.",
            "Новое название пустое или уже используется.",
            "Категория переименована у всех товаров.",
            "Категория используется товарами. Сначала перенеси эти товары в другую категорию.",
            "РЕДАКТОР АПТЕЧЕК И СОСТАВА",
            "Можно создавать и удалять кейсы, менять название, описание, цену, цвет, изображение, видимость и любые предметы с вероятностями. Сумма шансов автоматически поддерживается на 100%.",
            "Доступна в каталоге аптечек",
            "Изображение кейса: заглушка",
            "Описание кейса",
            "Создать аптечку",
            "Загрузить обложку…",
            "Сохранить аптечку",
            "Удалить аптечку",
            "СОДЕРЖИМОЕ ВЫБРАННОЙ АПТЕЧКИ",
            "Добавить награду",
            "Применить вес",
            "Убрать награду",
            "Вес 10000 = 100%. Например, 2500 = 25%. Изменение веса одной награды компенсируется за счёт другой.",
            "В проекте предусмотрено не более 10 аптечек.",
            "Сначала добавь коллекционную позицию.",
            "Сначала выбери аптечку.",
            "Выбери аптечку или создай новую.",
            "Название 2–80 символов, цена 1–1 000 000 FC.",
            "Цвет должен быть в формате #RRGGBB или именованным цветом.",
            "Сначала исправь состав: ",
            "Настройки аптечки сохранены.",
            "Выбери аптечку.",
            "Выбери аптечку и коллекционную позицию.",
            "Этот предмет уже есть в аптечке.",
            "Вес новой награды должен быть от 1 до 9999.",
            "У существующих наград недостаточно веса для перераспределения.",
            "Выбери награду и задай вес от 1 до 9999.",
            "У единственной награды вес всегда равен 10000.",
            "Другой награде не хватает веса для компенсации.",
            "Выбери награду для удаления.",
            "Нельзя удалить единственную награду. Добавь другую сначала.",
            "РЕДАКТОР ТЕКСТОВ ИНТЕРФЕЙСА",
            "Тексты, созданные через общие элементы интерфейса, можно переопределить здесь. Ключ — исходная надпись, значение — то, что увидит пользователь. Описания товаров и аптечек редактируются в их разделах.",
            "Исходный текст / ключ",
            "Новый текст",
            "Сохранить перевод",
            "Сбросить к исходному",
            "Обновить интерфейс",
            "Ключ и новый текст должны быть заполнены; максимум 10000 символов на поле.",
            "Текст сохранён. Обнови интерфейс, чтобы увидеть изменения.",
            "УПРАВЛЕНИЕ АККАУНТАМИ",
            "Можно менять логин, имя, роль, баланс и пароль. Удаление аккаунта удаляет его личный инвентарь и резервы, но не трогает товары и общую статистику кейсов.",
            "Сохранить аккаунт",
            "Удалить аккаунт",
            "Выбери аккаунт.",
            "Проверь логин (3–20 символов), имя (2–40), баланс (0–1 млрд FC) и роль.",
            "Такой логин уже используется.",
            "Нельзя снять роль администратора с текущего аккаунта.",
            "В системе должен остаться хотя бы один администратор.",
            "Новый пароль должен содержать не менее 8 символов.",
            "Аккаунт обновлён.",
            "Нельзя удалить текущий аккаунт администратора.",
            "Нельзя удалить последнего администратора.",
            "Фарм-Плюс 24 · внимание",
            "Проверка данных обнаружила проблемы:\n- ",
            "Продать все количество выбранных предметов?",
            "Наименование",
            "Категория",
            "Остаток",
            "Предмет",
            "Стоимость, FC",
            "Редкость",
            "Шанс",
            "Количество",
            "Игровая стоимость",
            "Название",
            "FC",
            "Тип",
            "Видим",
            "Цена FC",
            "Активна",
            "Наград",
            "Вес",
            "Шанс %",
            "Стоимость",
            "Исходный текст (ключ)",
            "Текущий текст",
            "Роль",
            "Открытия",
            "Позиция",
            "Кол-во",
            "Создано / клиент",
            "Истекает",
            "Статус",
        ];
        var keys = builtIn.Concat(discovered).Concat(_knownUiTexts).Concat(_store.Data.TextOverrides.Keys).Distinct(StringComparer.Ordinal).OrderBy(x => x).ToList();
        var allRows = keys.Select(k => new TextOverrideRow(k, _store.Data.TextOverrides.TryGetValue(k, out string? v) ? v : k)).ToList();
        var filter = AdminInput("Поиск по текстам интерфейса"); filter.Width = 430; filter.Margin = new Thickness(0, 8, 0, 8);
        panel.Children.Add(filter);
        var grid = CreateDataGrid(allRows, ("Исходный текст (ключ)", "Key", 390), ("Текущий текст", "Value", 440));
        grid.Height = 390; panel.Children.Add(grid);
        filter.TextChanged += (_, _) =>
        {
            string term = filter.Text.Trim();
            grid.ItemsSource = string.IsNullOrEmpty(term) ? allRows : allRows.Where(row => row.Key.Contains(term, StringComparison.OrdinalIgnoreCase) || row.Value.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        };
        var keyBox = new TextBox { Height = 130, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(9), Margin = new Thickness(0, 10, 0, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#FFFFFF" : "#263B31") };
        var valueBox = new TextBox { Height = 180, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#FFFFFF" : "#263B31") };
        panel.Children.Add(TextBlockOf("Исходный текст / ключ", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); panel.Children.Add(keyBox);
        panel.Children.Add(TextBlockOf("Новый текст", 10, _gameMode ? "#BFD0E5" : "#5A6D62", FontWeights.Bold)); panel.Children.Add(valueBox);
        grid.SelectionChanged += (_, _) =>
        {
            if (grid.SelectedItem is TextOverrideRow row) { keyBox.Text = row.Key; valueBox.Text = row.Value; }
        };
        var buttons = new WrapPanel(); var save = ActionButton("Сохранить перевод", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF"); var reset = SecondaryButton("Сбросить к исходному"); var refresh = SecondaryButton("Обновить интерфейс");
        buttons.Children.Add(save); buttons.Children.Add(reset); buttons.Children.Add(refresh); panel.Children.Add(buttons);
        save.Click += (_, _) =>
        {
            string key = keyBox.Text; string value = valueBox.Text;
            if (string.IsNullOrWhiteSpace(key) || key.Length > 10000 || string.IsNullOrWhiteSpace(value) || value.Length > 10000) { ShowNotice("Ключ и новый текст должны быть заполнены; максимум 10000 символов на поле.", true); return; }
            _store.Data.TextOverrides[key] = value; _store.Save(); ShowNotice("Текст сохранён. Обнови интерфейс, чтобы увидеть изменения.", false); ShowAdmin();
        };
        reset.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(keyBox.Text)) return;
            _store.Data.TextOverrides.Remove(keyBox.Text); _store.Save(); ShowAdmin();
        };
        refresh.Click += (_, _) => { BuildShell(); };
        return panel;
    }

    private UIElement BuildAdminSettingsTab()
    {
        var settings = _store.Data.Settings;
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("ОБЩИЕ НАСТРОЙКИ И ЭКОНОМИКА", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Параметры применяются к новым аккаунтам, продаже предметов, достижениям и резервированию. Существующие балансы и уже созданные резервы не переписываются.", 11, _gameMode ? "#9FAFC5" : "#738278"));

        var startBalance = AdminInput("Стартовый баланс FC"); startBalance.Width = 210; startBalance.Text = settings.StartingBalance.ToString(CultureInfo.InvariantCulture);
        var salePercent = AdminInput("Возврат при продаже, %"); salePercent.Width = 210; salePercent.Text = settings.SalePercent.ToString(CultureInfo.InvariantCulture);
        var minReservation = AdminInput("Минимум резерва, мин"); minReservation.Width = 210; minReservation.Text = settings.ReservationMinMinutes.ToString(CultureInfo.InvariantCulture);
        var maxReservation = AdminInput("Максимум резерва, мин"); maxReservation.Width = 210; maxReservation.Text = settings.ReservationMaxMinutes.ToString(CultureInfo.InvariantCulture);
        var firstCase = AdminInput("Бонус за 1 кейс, FC"); firstCase.Width = 210; firstCase.Text = settings.FirstCaseBonus.ToString(CultureInfo.InvariantCulture);
        var fiveCases = AdminInput("Бонус за 5 кейсов, FC"); fiveCases.Width = 210; fiveCases.Text = settings.FiveCasesBonus.ToString(CultureInfo.InvariantCulture);
        var tenCases = AdminInput("Бонус за 10 кейсов, FC"); tenCases.Width = 210; tenCases.Text = settings.TenCasesBonus.ToString(CultureInfo.InvariantCulture);
        var firstUpgrade = AdminInput("Бонус за первый апгрейд, FC"); firstUpgrade.Width = 210; firstUpgrade.Text = settings.FirstUpgradeBonus.ToString(CultureInfo.InvariantCulture);
        var firstSale = AdminInput("Бонус за первую продажу, FC"); firstSale.Width = 210; firstSale.Text = settings.FirstSaleBonus.ToString(CultureInfo.InvariantCulture);

        var fields = new WrapPanel { Margin = new Thickness(0, 14, 0, 12) };
        foreach (var field in new[] { startBalance, salePercent, minReservation, maxReservation, firstCase, fiveCases, tenCases, firstUpgrade, firstSale }) fields.Children.Add(field);
        panel.Children.Add(fields);
        panel.Children.Add(TextBlockOf("Ограничения: стартовый баланс 0–1 млрд FC; процент продажи 1–100%; срок резерва 1–10080 минут (не более 7 дней); каждый бонус 0–1 000 000 FC.", 10, _gameMode ? "#9FAFC5" : "#738278"));
        var save = ActionButton("Сохранить настройки", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF");
        save.Margin = new Thickness(0, 12, 0, 0);
        panel.Children.Add(save);
        save.Click += (_, _) =>
        {
            if (!int.TryParse(startBalance.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int start) || start is < 0 or > 1_000_000_000 ||
                !decimal.TryParse(salePercent.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal sale) || sale is < 1 or > 100 ||
                !int.TryParse(minReservation.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int min) || min is < 1 or > 10_080 ||
                !int.TryParse(maxReservation.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int max) || max < min || max > 10_080 ||
                !int.TryParse(firstCase.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b1) || b1 is < 0 or > 1_000_000 ||
                !int.TryParse(fiveCases.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b5) || b5 is < 0 or > 1_000_000 ||
                !int.TryParse(tenCases.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b10) || b10 is < 0 or > 1_000_000 ||
                !int.TryParse(firstUpgrade.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bu) || bu is < 0 or > 1_000_000 ||
                !int.TryParse(firstSale.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bs) || bs is < 0 or > 1_000_000)
            {
                ShowNotice("Проверь настройки: допустимые пределы указаны над кнопкой сохранения.", true);
                return;
            }
            settings.StartingBalance = start; settings.SalePercent = sale;
            settings.ReservationMinMinutes = min; settings.ReservationMaxMinutes = max;
            settings.FirstCaseBonus = b1; settings.FiveCasesBonus = b5; settings.TenCasesBonus = b10;
            settings.FirstUpgradeBonus = bu; settings.FirstSaleBonus = bs;
            _store.Save();
            ShowNotice("Настройки сохранены. Новые значения применяются к следующим операциям и новым аккаунтам.", false);
            ShowAdmin();
        };
        return panel;
    }

    private UIElement BuildAdminUsersTab()
    {
        var panel = PagePanel();
        panel.Children.Add(TextBlockOf("УПРАВЛЕНИЕ АККАУНТАМИ", 12, _gameMode ? "#70C5FF" : "#16845B", FontWeights.Bold));
        panel.Children.Add(TextBlockOf("Можно менять логин, имя, роль, баланс и пароль. Удаление аккаунта удаляет его личный инвентарь и резервы, но не трогает товары и общую статистику кейсов.", 11, _gameMode ? "#9FAFC5" : "#738278"));
        var grid = CreateDataGrid(_store.Data.Users.OrderBy(u => u.Username).Select(u => new AdminUserRow(u.Id, u.Username, u.DisplayName, u.Role, RoleName(u.Role), u.FarmCoins, u.TotalCaseOpens)).ToList(),
            ("Логин", "Username", 150), ("Отображаемое имя", "DisplayName", 200), ("Роль", "RoleDisplay", 140), ("FC", "FarmCoins", 90), ("Открытия", "TotalCaseOpens", 90));
        grid.Height = 260; panel.Children.Add(grid);
        var username = AdminInput("Логин"); username.Width = 200;
        var display = AdminInput("Отображаемое имя"); display.Width = 240;
        var coins = AdminInput("Баланс FC");
        var role = new ComboBox { Width = 170, Height = 38, Margin = new Thickness(0, 0, 8, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31") };
        foreach (UserRole roleValue in Enum.GetValues<UserRole>()) role.Items.Add(new ComboBoxItem { Content = T(RoleName(roleValue)), Tag = roleValue });
        ConfigureComboBoxPalette(role, _gameMode);
        var password = new PasswordBox { Width = 220, Height = 38, Padding = new Thickness(9, 6, 9, 5), Margin = new Thickness(0, 0, 8, 8), Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31"), BorderBrush = BrushFrom(_gameMode ? "#3A4B65" : "#DCE7E0"), ToolTip = T("Новый пароль (необязательно)") };
        var form = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        form.Children.Add(username); form.Children.Add(display); form.Children.Add(coins); form.Children.Add(role); form.Children.Add(password); panel.Children.Add(form);
        var buttons = new WrapPanel(); var create = SecondaryButton("Создать аккаунт"); var save = ActionButton("Сохранить аккаунт", _gameMode ? "#1768C7" : "#16845B", "#FFFFFF"); var remove = ActionButton("Удалить аккаунт", "#A33E4B", "#FFFFFF"); buttons.Children.Add(create); buttons.Children.Add(save); buttons.Children.Add(remove); panel.Children.Add(buttons);
        create.Click += (_, _) =>
        {
            string login = username.Text.Trim(); string name = display.Text.Trim();
            if (login.Length is < 3 or > 20 || login.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-')) || name.Length is < 2 or > 40 ||
                !int.TryParse(coins.Text, out int balance) || balance is < 0 or > 1_000_000_000 || role.SelectedItem is not ComboBoxItem createRoleItem || createRoleItem.Tag is not UserRole newRole || password.Password.Length < 8)
            { ShowNotice("Для нового аккаунта укажи уникальный логин, имя, роль, баланс и пароль не короче 8 символов.", true); return; }
            if (_store.Data.Users.Any(u => string.Equals(u.Username, login, StringComparison.OrdinalIgnoreCase))) { ShowNotice("Такой логин уже используется.", true); return; }
            var hash = PasswordService.CreateHash(password.Password);
            _store.Data.Users.Add(new UserAccount { Username = login, DisplayName = name, Role = newRole, FarmCoins = balance, PasswordSalt = hash.Salt, PasswordHash = hash.Hash });
            _store.Save(); ShowNotice("Аккаунт создан.", false); BuildShell();
        };
        grid.SelectionChanged += (_, _) =>
        {
            if (grid.SelectedItem is AdminUserRow row)
            {
                username.Text = row.Username; display.Text = row.DisplayName; coins.Text = row.FarmCoins.ToString(CultureInfo.InvariantCulture); role.SelectedItem = role.Items.OfType<ComboBoxItem>().FirstOrDefault(item => item.Tag is UserRole value && value == row.Role); password.Clear();
            }
        };
        save.Click += (_, _) =>
        {
            if (grid.SelectedItem is not AdminUserRow row) { ShowNotice("Выбери аккаунт.", true); return; }
            string login = username.Text.Trim(); string name = display.Text.Trim();
            if (login.Length is < 3 or > 20 || login.Any(c => !(char.IsLetterOrDigit(c) || c is '_' or '-')) || name.Length is < 2 or > 40 ||
                !int.TryParse(coins.Text, out int balance) || balance is < 0 or > 1_000_000_000 || role.SelectedItem is not ComboBoxItem editRoleItem || editRoleItem.Tag is not UserRole newRole)
            { ShowNotice("Проверь логин (3–20 символов), имя (2–40), баланс (0–1 млрд FC) и роль.", true); return; }
            var user = _store.FindUser(row.UserId)!;
            if (_store.Data.Users.Any(u => u.Id != user.Id && string.Equals(u.Username, login, StringComparison.OrdinalIgnoreCase))) { ShowNotice("Такой логин уже используется.", true); return; }
            if (user.Id == _currentUser!.Id && newRole != UserRole.Administrator) { ShowNotice("Нельзя снять роль администратора с текущего аккаунта.", true); return; }
            if (user.Role == UserRole.Administrator && newRole != UserRole.Administrator && _store.Data.Users.Count(u => u.Role == UserRole.Administrator) <= 1) { ShowNotice("В системе должен остаться хотя бы один администратор.", true); return; }
            if (!string.IsNullOrEmpty(password.Password) && password.Password.Length < 8) { ShowNotice("Новый пароль должен содержать не менее 8 символов.", true); return; }
            user.Username = login; user.DisplayName = name; user.FarmCoins = balance; user.Role = newRole;
            if (!string.IsNullOrEmpty(password.Password)) { var hash = PasswordService.CreateHash(password.Password); user.PasswordSalt = hash.Salt; user.PasswordHash = hash.Hash; }
            _store.Save(); _currentUser = _store.FindUser(_currentUser.Id); ShowNotice("Аккаунт обновлён.", false); BuildShell();
        };
        remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is not AdminUserRow row) { ShowNotice("Выбери аккаунт.", true); return; }
            var user = _store.FindUser(row.UserId)!;
            if (user.Id == _currentUser!.Id) { ShowNotice("Нельзя удалить текущий аккаунт администратора.", true); return; }
            if (user.Role == UserRole.Administrator && _store.Data.Users.Count(u => u.Role == UserRole.Administrator) <= 1) { ShowNotice("Нельзя удалить последнего администратора.", true); return; }
            if (MessageBox.Show(this, T($"Удалить аккаунт {user.Username} и его личные данные?"), T("Удаление аккаунта"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            _store.Data.Inventory.RemoveAll(x => x.UserId == user.Id); _store.Data.Reservations.RemoveAll(x => x.UserId == user.Id); _store.Data.AchievementClaims.RemoveAll(x => x.UserId == user.Id); _store.Data.Users.Remove(user); _store.Save(); ShowAdmin();
        };
        if (grid.Items.Count > 0) grid.SelectedIndex = 0;
        return panel;
    }

    private sealed record TextOverrideRow(string Key, string Value);

    private void StartFeedTimer()
    {
        if (_feedItems is null) return;
        _feedItems.Children.Clear();
        for (int i = 0; i < 4; i++) AddFakeFeedEntry();
        _feedTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
        _feedTimer.Tick += (_, _) => AddFakeFeedEntry();
        _feedTimer.Start();
    }

    private void StopFeedTimer()
    {
        if (_feedTimer is null) return;
        _feedTimer.Stop();
        _feedTimer = null;
        _feedItems = null;
    }

    private void StopGamePromoTimer()
    {
        if (_gamePromoTimer is null) return;
        _gamePromoTimer.Stop();
        _gamePromoTimer = null;
    }

    private void AddFakeFeedEntry()
    {
        if (_feedItems is null) return;
        var activeCases = _store.Data.Cases.Where(c => c.IsActive && c.Rewards.Count > 0).ToList();
        if (activeCases.Count == 0) return;
        var caseDefinition = activeCases[Random.Shared.Next(activeCases.Count)];
        if (caseDefinition.Rewards.Count == 0) return;
        long totalWeight = caseDefinition.Rewards.Sum(r => (long)r.Weight);
        if (totalWeight <= 0) return;
        long roll = Random.Shared.NextInt64(totalWeight);
        long cumulative = 0;
        CaseReward reward = caseDefinition.Rewards[^1];
        foreach (var candidate in caseDefinition.Rewards)
        {
            if (candidate.Weight <= 0) continue;
            cumulative += candidate.Weight;
            if (roll < cumulative) { reward = candidate; break; }
        }
        string name = _fakeNames[Random.Shared.Next(_fakeNames.Length)];
        string product = _store.FindProduct(reward.ProductId)?.Name ?? "Неизвестный предмет";
        var entry = new Border { Background = BrushFrom("#252D3D"), CornerRadius = new CornerRadius(8), Padding = new Thickness(9), Margin = new Thickness(0, 3, 0, 3) };
        var stack = new StackPanel();
        stack.Children.Add(TextBlockOf(name, 10, "#BFB5FF", FontWeights.Bold));
        stack.Children.Add(TextBlockOf($"получил: {product}", 10, "#E5E8F0"));
        stack.Children.Add(TextBlockOf(caseDefinition.Name, 8, "#8D98AD"));
        entry.Child = stack;
        _feedItems.Children.Insert(0, entry);
        while (_feedItems.Children.Count > 8) _feedItems.Children.RemoveAt(_feedItems.Children.Count - 1);
    }

    private void RefreshBalance()
    {
        if (_currentUser is null) return;
        _currentUser = _store.FindUser(_currentUser.Id);
        if (_balanceText is not null) _balanceText.Text = T($"{_currentUser?.FarmCoins ?? 0:N0} FC");
        if (_rewardImageButton is not null)
            _rewardImageButton.Visibility = (_currentUser.FarmCoins < 1_000 && _currentUser.RewardImageViewsUsed < 3)
                ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowRewardImage()
    {
        if (_currentUser is null) return;
        _currentUser = _store.FindUser(_currentUser.Id);
        if (_currentUser is null || _currentUser.FarmCoins >= 1_000 || _currentUser.RewardImageViewsUsed >= 3)
        {
            RefreshBalance();
            return;
        }

        string imagePath = Path.Combine(AppContext.BaseDirectory, "assets", "reward-ad", "reward-ad.png");
        if (!File.Exists(imagePath))
        {
            MessageBox.Show("Не найден файл assets/reward-ad/reward-ad.png", "Бонус", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var rewardWindow = new Window
        {
            Title = "Бонус FarmPlus24",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowState = WindowState.Maximized,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            Topmost = true,
            Background = Brushes.Black,
            ShowInTaskbar = false
        };
        var layout = new Grid();
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        layout.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform });
        var countdown = TextBlockOf("20", 24, "#FFFFFF", FontWeights.Bold);
        countdown.HorizontalAlignment = HorizontalAlignment.Right;
        countdown.VerticalAlignment = VerticalAlignment.Top;
        countdown.Margin = new Thickness(0, 24, 30, 0);
        countdown.Background = BrushFrom("#99000000");
        countdown.Padding = new Thickness(16, 8, 16, 8);
        layout.Children.Add(countdown);
        rewardWindow.Content = layout;

        int secondsLeft = 20;
        bool completed = false;
        rewardWindow.Closing += (_, e) => { if (!completed) e.Cancel = true; };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            secondsLeft--;
            countdown.Text = secondsLeft.ToString(CultureInfo.InvariantCulture);
            if (secondsLeft > 0) return;
            timer.Stop();
            completed = true;
            var result = _game.ClaimRewardImageView(_currentUser.Id);
            if (result.Success)
            {
                RefreshBalance();
                MessageBox.Show(result.Message, "Бонус получен", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else MessageBox.Show(result.Message, "Бонус", MessageBoxButton.OK, MessageBoxImage.Information);
            rewardWindow.Close();
        };
        rewardWindow.Closed += (_, _) => timer.Stop();
        rewardWindow.Loaded += (_, _) => timer.Start();
        rewardWindow.ShowDialog();
    }

    private void SetContent(UIElement element)
    {
        if (_contentHost is null) return;
        _contentHost.Children.Clear();
        _contentHost.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = element
        });
    }

    private StackPanel PagePanel() => new() { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 10, 0) };

    private UIElement PageHeading(string title, string subtitle)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        stack.Children.Add(TextBlockOf(title, 26, _gameMode ? "#FFFFFF" : "#17352B", FontWeights.Bold));
        stack.Children.Add(TextBlockOf(subtitle, 12, _gameMode ? "#AEB8CA" : "#76867D"));
        return stack;
    }

    private Border Card(string? background = null, string? border = null) => new()
    {
        Background = BrushFrom(background ?? (_gameMode ? "#1B2230" : "#FFFFFF")),
        BorderBrush = BrushFrom(border ?? (_gameMode ? "#30394B" : "#E2EBE4")),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14),
        Padding = new Thickness(16),
        Margin = new Thickness(0, 0, 0, 14)
    };

    private static string ProductAssetPath(Product product) =>
        string.IsNullOrWhiteSpace(product.ImagePath)
            ? $"assets/products/product-{product.Id}.png"
            : product.ImagePath;

    private static string DefaultCaseImagePath(CaseDefinition definition, int slot)
    {
        string file = definition.Id switch
        {
            "booster" => "case-booster.png",
            "stalker" => "case-stalker.png",
            "polar-bear" => "case-polar-bear.png",
            "freddy" => "case-freddy.png",
            _ => $"case-{slot:00}.png"
        };
        return $"assets/cases/{file}";
    }

    private UIElement CreateArtOrPlaceholder(string relativePath, string placeholderText, string background, string foreground)
    {
        if (!string.IsNullOrWhiteSpace(relativePath))
        {
            try
            {
                string basePath = Path.GetFullPath(AppContext.BaseDirectory);
                string imagesPath = Path.GetFullPath(_store.ImagesDirectory);
                string fullPath = Path.IsPathRooted(relativePath)
                    ? Path.GetFullPath(relativePath)
                    : Path.GetFullPath(Path.Combine(basePath, relativePath.Replace('/', Path.DirectorySeparatorChar)));
                bool insideAppAssets = IsPathInside(basePath, fullPath);
                bool insideUploadedAssets = IsPathInside(imagesPath, fullPath);
                if (File.Exists(fullPath) && (insideAppAssets || insideUploadedAssets))
                {
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                    bitmap.EndInit();
                    var image = new Image
                    {
                        Source = bitmap,
                        Stretch = Stretch.Uniform,
                        SnapsToDevicePixels = true,
                        UseLayoutRounding = true
                    };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    return image;
                }
            }
            catch
            {
                // Отсутствующий или повреждённый пользовательский арт не должен мешать запуску терминала.
            }
        }

        return new TextBlock
        {
            Text = T(placeholderText),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = BrushFrom(foreground),
            Background = BrushFrom(background),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
    }

    private static bool IsPathInside(string rootDirectory, string filePath)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory)) + Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(filePath);
        return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private DataGrid CreateDataGrid<TRow>(IEnumerable<TRow> rows, params (string Header, string Path, double Width)[] columns)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Single,
            SelectionUnit = DataGridSelectionUnit.FullRow,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            RowHeight = 38,
            ColumnHeaderHeight = 38,
            FontSize = 12,
            Background = BrushFrom(_gameMode ? "#1B2230" : "#FFFFFF"),
            Foreground = BrushFrom(_gameMode ? "#E4E8F2" : "#2B4035"),
            BorderBrush = BrushFrom(_gameMode ? "#30394B" : "#E2EBE4"),
            BorderThickness = new Thickness(1),
            RowBackground = BrushFrom(_gameMode ? "#1B2230" : "#FFFFFF"),
            AlternatingRowBackground = BrushFrom(_gameMode ? "#202838" : "#F7FAF8"),
            HorizontalGridLinesBrush = BrushFrom(_gameMode ? "#30394B" : "#EDF1EE"),
            VerticalGridLinesBrush = Brushes.Transparent,
            RowHeaderWidth = 0
        };
        var cellTextStyle = new Style(typeof(TextBlock));
        cellTextStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, BrushFrom(_gameMode ? "#F0F4FA" : "#263B31")));
        cellTextStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
        cellTextStyle.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(6, 0, 4, 0)));
        var headerStyle = new Style(typeof(DataGridColumnHeader));
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, BrushFrom(_gameMode ? "#26364D" : "#EAF2ED")));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, BrushFrom(_gameMode ? "#F0F4FA" : "#1E352B")));
        headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 4, 8, 4)));
        grid.ColumnHeaderStyle = headerStyle;
        var rowStyle = new Style(typeof(DataGridRow));
        rowStyle.Setters.Add(new Setter(Control.ForegroundProperty, BrushFrom(_gameMode ? "#F0F4FA" : "#263B31")));
        var selectedTrigger = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, BrushFrom(_gameMode ? "#285D8F" : "#CDEBDD")));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, BrushFrom(_gameMode ? "#FFFFFF" : "#17352B")));
        rowStyle.Triggers.Add(selectedTrigger);
        grid.RowStyle = rowStyle;
        var cellStyle = new Style(typeof(DataGridCell));
        cellStyle.Setters.Add(new Setter(Control.ForegroundProperty, BrushFrom(_gameMode ? "#F0F4FA" : "#263B31")));
        cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        var selectedCellTrigger = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
        selectedCellTrigger.Setters.Add(new Setter(Control.BackgroundProperty, BrushFrom(_gameMode ? "#285D8F" : "#CDEBDD")));
        selectedCellTrigger.Setters.Add(new Setter(Control.ForegroundProperty, BrushFrom(_gameMode ? "#FFFFFF" : "#17352B")));
        cellStyle.Triggers.Add(selectedCellTrigger);
        grid.CellStyle = cellStyle;
        foreach (var col in columns)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = T(col.Header),
                Binding = new System.Windows.Data.Binding(col.Path),
                Width = new DataGridLength(col.Width),
                ElementStyle = cellTextStyle
            });
        }
        grid.ItemsSource = rows;
        return grid;
    }

    private DataGrid CreateReservationGrid(IEnumerable<ReservationRow> rows)
    {
        return CreateDataGrid(rows,
            ("Позиция", "ProductName", 230), ("Кол-во", "Quantity", 70), ("Создано / клиент", "Created", 180), ("Истекает", "Expires", 160), ("Статус", "Status", 160));
    }

    private void AddStat(Panel panel, string title, string value)
    {
        var card = new Border { Width = 190, Background = BrushFrom(_gameMode ? "#1B2230" : "#FFFFFF"), BorderBrush = BrushFrom(_gameMode ? "#30394B" : "#E2EBE4"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Margin = new Thickness(0, 0, 10, 10) };
        var stack = new StackPanel();
        stack.Children.Add(TextBlockOf(title, 10, _gameMode ? "#AEB8CA" : "#7A8A80"));
        stack.Children.Add(TextBlockOf(value, 21, _gameMode ? "#FFFFFF" : "#17352B", FontWeights.Bold));
        card.Child = stack;
        panel.Children.Add(card);
    }

    private void ConfigureComboBoxPalette(ComboBox comboBox, bool dark)
    {
        Brush background = BrushFrom(dark ? "#26364D" : "#F1F6F3");
        Brush foreground = BrushFrom(dark ? "#F4F7FC" : "#1E352B");
        Brush selectedBackground = BrushFrom(dark ? "#315D86" : "#CDEBDD");
        comboBox.Background = background;
        comboBox.Foreground = foreground;
        comboBox.BorderBrush = BrushFrom(dark ? "#526985" : "#C8D9CE");
        var itemStyle = new Style(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, background));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 6, 9, 6)));
        var highlighted = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
        highlighted.Setters.Add(new Setter(Control.BackgroundProperty, selectedBackground));
        highlighted.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        itemStyle.Triggers.Add(highlighted);
        var selected = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Control.BackgroundProperty, selectedBackground));
        selected.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        itemStyle.Triggers.Add(selected);
        comboBox.ItemContainerStyle = itemStyle;
    }

    private TextBox AdminInput(string placeholder)
    {
        return new TextBox { Width = 135, Height = 38, Margin = new Thickness(0, 0, 6, 8), Padding = new Thickness(9, 6, 9, 5), FontSize = 12, ToolTip = T(placeholder), VerticalContentAlignment = VerticalAlignment.Center, Background = BrushFrom(_gameMode ? "#1B2638" : "#FFFFFF"), Foreground = BrushFrom(_gameMode ? "#F1F5FC" : "#263B31"), BorderBrush = BrushFrom(_gameMode ? "#3A4B65" : "#DCE7E0") };
    }

    private Button ActionButton(string label, string background, string foreground)
    {
        return new Button
        {
            Content = T(label),
            Background = BrushFrom(background),
            Foreground = BrushFrom(foreground),
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(16, 9, 16, 9),
            Height = 40,
            MinWidth = 120,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Cursor = Cursors.Hand
        };
    }

    private Button SecondaryButton(string label)
    {
        return new Button { Content = T(label), Background = BrushFrom(_gameMode ? "#30394B" : "#EAF2ED"), Foreground = BrushFrom(_gameMode ? "#D5DCEC" : "#315244"), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(15, 8, 15, 8), FontSize = 12, Cursor = Cursors.Hand };
    }

    private Button SmallModeButton(string label, bool active)
    {
        return new Button
        {
            Content = T(label),
            Height = 36,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 4, 0),
            Background = BrushFrom(active ? (_gameMode ? "#5946B7" : "#16845B") : (_gameMode ? "#262D3B" : "#F1F5F2")),
            Foreground = BrushFrom(active ? "#FFFFFF" : (_gameMode ? "#B2BDD0" : "#52665A")),
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Cursor = Cursors.Hand
        };
    }

    private Button FlatTextButton(string label) => new()
    {
        Content = T(label),
        Background = Brushes.Transparent,
        Foreground = BrushFrom("#16845B"),
        BorderBrush = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(4),
        FontSize = 12,
        Cursor = Cursors.Hand,
        HorizontalAlignment = HorizontalAlignment.Center
    };

    private TextBlock FieldLabel(string label) => TextBlockOf(label, 11, "#4F6258", FontWeights.SemiBold);
    private Border Pill(string text, string bg, string fg) => new() { Background = BrushFrom(bg), CornerRadius = new CornerRadius(50), Padding = new Thickness(13, 7, 13, 7), Child = TextBlockOf(text, 9, fg, FontWeights.Bold), HorizontalAlignment = HorizontalAlignment.Left };
    private static UIElement Spacer(double height) => new Border { Height = height };
    private static UIElement SpacerWidth(double width) => new Border { Width = width };
    private string T(string text)
    {
        _knownUiTexts.Add(text);
        return _store.Data.TextOverrides.TryGetValue(text, out string? replacement) && !string.IsNullOrWhiteSpace(replacement) ? replacement : text;
    }
    private TextBlock TextBlockOf(string text, double size, string color, FontWeight? weight = null) => new() { Text = T(text), FontSize = size, Foreground = BrushFrom(color), FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3) };
    private static Color ColorFrom(string color)
    {
        try { return (Color)ColorConverter.ConvertFromString(color)!; }
        catch { return Color.FromRgb(110, 125, 145); }
    }
    private static SolidColorBrush BrushFrom(string color) => new(ColorFrom(color));
    private string RoleName(UserRole role) => T(role switch { UserRole.Administrator => "Администратор", UserRole.Pharmacist => "Фармацевт", _ => "Покупатель" });
    private string RarityName(Rarity rarity) => T(rarity switch { Rarity.Common => "Обычная", Rarity.Uncommon => "Необычная", Rarity.Rare => "Редкая", Rarity.Epic => "Эпическая", _ => "Легендарная" });
    private static string RarityColor(Rarity rarity) => rarity switch { Rarity.Common => "#AAB3C2", Rarity.Uncommon => "#50C878", Rarity.Rare => "#55A9F5", Rarity.Epic => "#A78BFA", _ => "#F1C75B" };

    private void ShowNotice(string message, bool error)
    {
        MessageBox.Show(this, T(message), error ? T("Фарм-Плюс 24 · внимание") : T("Фарм-Плюс 24"), MessageBoxButton.OK, error ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            ShowNotice(TextDocumentService.Load("Content/terminal-help.txt"), false);
            e.Handled = true;
        }
        else if (e.Key == Key.F5 && _currentUser is not null)
        {
            Navigate(_activePage);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _currentUser is not null)
        {
            _gameMode = false;
            _activePage = "catalog";
            BuildShell();
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && _currentUser is not null)
        {
            if (_gameMode) { _gameMode = false; _activePage = "catalog"; BuildShell(); }
            Navigate("catalog");
            Dispatcher.BeginInvoke(new Action(() => { if (_catalogSearchBox is not null) { Keyboard.Focus(_catalogSearchBox); _catalogSearchBox.Focus(); } }));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _currentUser is null && !_registerMode)
        {
            var user = _store.Authenticate(_loginUserBox?.Text ?? "", _loginPasswordBox?.Password ?? "");
            if (user is null) ShowNotice("Неверный логин или пароль.", true);
            else { _currentUser = user; BuildShell(); }
            e.Handled = true;
        }
    }

    private sealed record CatalogRow(string ProductId, string Name, string Category, decimal GameValue, int Stock, string Rarity, bool IsFictional);
    private sealed record ReservationRow(string Id, string ProductName, int Quantity, string Created, string Expires, string Status);
    private sealed record AdminProductRow(string ProductId, string Name, string Category, decimal GameValue, int Stock, Rarity Rarity, string RarityDisplay, bool IsFictional, bool IsVisible)
    {
        public string Type => IsFictional ? "Коллекционные позиции" : "Реальный каталог";
    }
    private sealed record AdminCaseRow(string CaseId, string Name, int Price, bool Active, int RewardCount);
    private sealed record AdminUserRow(string UserId, string Username, string DisplayName, UserRole Role, string RoleDisplay, int FarmCoins, int TotalCaseOpens);
    private sealed record AdminRewardRow(string ProductId, string Name, int Weight, string Rarity, decimal Value, double Chance);
}
