using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Views;

public partial class AddressSelectionWindow : Window
{
    private sealed record SavedLocationRowItem(
        string Id,
        string DisplayTitle,
        string ToolTipText,
        bool IsActive,
        System.Windows.Media.Brush ActiveIndicatorBrush,
        System.Windows.Media.Brush RowBackground,
        System.Windows.Media.Brush RowBorderBrush,
        FontWeight TitleWeight,
        string PrimaryStarGlyph,
        System.Windows.Media.Brush PrimaryStarBrush,
        string PrimaryStarToolTip);

    private readonly SettingsService _settingsService;
    private readonly Func<Task> _onLocationsChangedAsync;
    private readonly KyivAddressLookupClient _lookupClient = new();
    private readonly Dictionary<string, System.Windows.Controls.Button> _regionGroupButtons = new(StringComparer.Ordinal);

    private CancellationTokenSource? _streetSearchCts;
    private CancellationTokenSource? _houseSearchCts;
    private CancellationTokenSource? _groupResolveCts;

    private enum EditorRegionMode
    {
        KyivCity,
        KyivRegion,
        Cherkasy
    }

    private bool _isUpdatingTextProgrammatically;
    private EditorRegionMode _editorMode = EditorRegionMode.KyivCity;
    private bool _hasTouchedEditor;
    private string? _editingLocationId;

    private AddressLookupItem? _selectedStreet;
    private AddressLookupItem? _selectedHouse;
    private SavedKyivAddress? _resolvedAddress;
    private CityAddressDisplayMode _selectedAddressDisplayMode = CityAddressDisplayMode.AddressAndGroup;
    private string _selectedRegionGroup = "5.1";

    public AddressSelectionWindow(SettingsService settingsService, Func<Task> onLocationsChangedAsync)
    {
        _settingsService = settingsService;
        _onLocationsChangedAsync = onLocationsChangedAsync;

        InitializeComponent();
        Closed += (_, _) => DisposeResources();

        // Ensure the user's current primary group/address is preserved before adding additional locations
        var primary = _settingsService.EnsurePrimaryLocationInitialized();
        if (SubQueueId.IsValidStandard(primary.SubQueue))
        {
            _selectedRegionGroup = primary.SubQueue;
        }

        BuildRegionGroupButtons();
        SetEditorMode(EditorRegionMode.KyivCity);
        RefreshSavedLocationsList();
        _hasTouchedEditor = false;

        Loaded += (_, _) =>
        {
            Activate();
            LabelTextBox.Focus();
        };
    }

    private void BuildRegionGroupButtons()
    {
        RegionGroupsGrid.Children.Clear();
        _regionGroupButtons.Clear();

        foreach (string group in SubQueueId.All)
        {
            string captured = group;
            var btn = new System.Windows.Controls.Button
            {
                Content = group,
                Margin = new Thickness(2.5),
                Height = 32,
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };

            btn.Template = CreateGroupButtonTemplate();
            btn.Click += (_, _) =>
            {
                _selectedRegionGroup = captured;
                _hasTouchedEditor = true;
                UpdateRegionGroupButtonStyles();
                ShowStandardQueuePreviewBanner();
                UpdateAddOrSaveButtonState();
            };

            _regionGroupButtons[group] = btn;
            RegionGroupsGrid.Children.Add(btn);
        }

        UpdateRegionGroupButtonStyles();
    }

    private static ControlTemplate CreateGroupButtonTemplate()
    {
        var template = new ControlTemplate(typeof(System.Windows.Controls.Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

        var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        contentFactory.SetValue(HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        contentFactory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        borderFactory.AppendChild(contentFactory);

        template.VisualTree = borderFactory;
        return template;
    }

    private void UpdateRegionGroupButtonStyles()
    {
        foreach (var (group, btn) in _regionGroupButtons)
        {
            bool selected = string.Equals(group, _selectedRegionGroup, StringComparison.Ordinal);
            btn.Background = selected
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x25, 0x63, 0xEB))
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF));
            btn.BorderBrush = selected
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x60, 0xA5, 0xFA))
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
            btn.Foreground = selected
                ? System.Windows.Media.Brushes.White
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE5, 0xE7, 0xEB));
        }
    }

    private void ShowStandardQueuePreviewBanner()
    {
        string text = _editorMode == EditorRegionMode.Cherkasy
            ? $"✓ Обрано: Черкаська обл. — Черга {_selectedRegionGroup} (АТ «Черкасиобленерго»)"
            : $"✓ Обрано: Київська обл. — Група {_selectedRegionGroup} (ДТЕК КРЕМ)";
        ShowSuccessBanner(text);
    }

    private void StyleModeButton(System.Windows.Controls.Button button, bool isActive)
    {
        button.Background = isActive
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x25, 0x63, 0xEB))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
        button.BorderBrush = isActive
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x60, 0xA5, 0xFA))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
        button.Foreground = isActive
            ? System.Windows.Media.Brushes.White
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xD1, 0xD5, 0xDB));
    }

    private void SetEditorMode(EditorRegionMode mode, bool markTouched = false)
    {
        _editorMode = mode;
        if (markTouched)
        {
            _hasTouchedEditor = true;
        }

        StyleModeButton(CityModeButton, mode == EditorRegionMode.KyivCity);
        StyleModeButton(RegionModeButton, mode == EditorRegionMode.KyivRegion);
        StyleModeButton(CherkasyModeButton, mode == EditorRegionMode.Cherkasy);

        bool isCity = mode == EditorRegionMode.KyivCity;
        CityAddressPanel.Visibility = isCity ? Visibility.Visible : Visibility.Collapsed;
        RegionGroupPanel.Visibility = isCity ? Visibility.Collapsed : Visibility.Visible;

        if (!isCity)
        {
            StandardQueuePromptText.Text = mode == EditorRegionMode.Cherkasy
                ? "Оберіть підчергу АТ «Черкасиобленерго» (Черкаська область):"
                : "Оберіть групу ДТЕК КРЕМ (Київська область):";
            ShowStandardQueuePreviewBanner();
        }
        else if (_resolvedAddress is not null)
        {
            ShowCityResolvedBanner();
        }
        else
        {
            ResultBanner.Visibility = Visibility.Collapsed;
        }

        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
    }

    private void UpdateAddressDisplayModeUI()
    {
        bool show = _editorMode == EditorRegionMode.KyivCity && _resolvedAddress is not null;
        AddressDisplayModePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

        StyleModeButton(DisplayModeBothButton, _selectedAddressDisplayMode == CityAddressDisplayMode.AddressAndGroup);
        StyleModeButton(DisplayModeGroupButton, _selectedAddressDisplayMode == CityAddressDisplayMode.GroupOnly);
        StyleModeButton(DisplayModeAddressButton, _selectedAddressDisplayMode == CityAddressDisplayMode.AddressOnly);
    }

    private void ShowCityResolvedBanner()
    {
        if (_resolvedAddress is null)
            return;

        var previewProfile = BuildProfileFromForm();
        string previewText = previewProfile is not null
            ? previewProfile.PopupHeaderTitle
            : ShortAddressFormatter.FormatFullAddress(_resolvedAddress.StreetName, _resolvedAddress.HouseName);

        ShowSuccessBanner(
            $"✓ Знайдено: {ShortAddressFormatter.FormatFullAddress(_resolvedAddress.StreetName, _resolvedAddress.HouseName)} — Група {_resolvedAddress.ResolvedQueue}\n" +
            $"Відображення: {previewText}");
    }

    private void RefreshSavedLocationsList()
    {
        var locations = _settingsService.Current.SavedLocations;
        string? activeId = _settingsService.Current.ActiveLocationId;

        if (locations.Count == 0)
        {
            SavedLocationsSection.Visibility = Visibility.Collapsed;
            SavedLocationsList.ItemsSource = null;
            return;
        }

        SavedLocationsSection.Visibility = Visibility.Visible;
        var rows = new List<SavedLocationRowItem>(locations.Count);
        foreach (var loc in locations)
        {
            bool isActive = string.Equals(loc.Id, activeId, StringComparison.OrdinalIgnoreCase);
            rows.Add(new SavedLocationRowItem(
                loc.Id,
                loc.ListTitle,
                loc.PopupFullToolTip,
                isActive,
                isActive
                    ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E))
                    : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x64, 0x74, 0x8B)),
                isActive
                    ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x2C, 0x3B, 0x82, 0xF6))
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
                isActive
                    ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x88, 0x60, 0xA5, 0xFA))
                    : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)),
                isActive ? FontWeights.SemiBold : FontWeights.Normal,
                loc.IsPrimary ? "★" : "☆",
                loc.IsPrimary
                    ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFB, 0xBF, 0x24))
                    : new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x9C, 0xA3, 0xAF)),
                loc.IsPrimary ? "Основна група / адреса" : "Зробити основною"));
        }

        SavedLocationsList.ItemsSource = rows;
    }

    private void ResetEditorForm()
    {
        _editingLocationId = null;
        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        _selectedAddressDisplayMode = CityAddressDisplayMode.AddressAndGroup;
        _hasTouchedEditor = false;

        EditorSectionTitle.Text = "Додати адресу / локацію";
        CancelEditButton.Visibility = Visibility.Collapsed;
        AddOrSaveButton.Content = "+ Додати до списку";

        _isUpdatingTextProgrammatically = true;
        LabelTextBox.Text = string.Empty;
        StreetTextBox.Text = string.Empty;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;

        HouseTextBox.IsEnabled = false;
        StreetListBox.Visibility = Visibility.Collapsed;
        StreetStatusText.Visibility = Visibility.Collapsed;
        HouseListBox.Visibility = Visibility.Collapsed;
        HouseStatusText.Visibility = Visibility.Collapsed;

        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
    }

    private bool HasValidFormEntry() =>
        _editorMode == EditorRegionMode.KyivCity
            ? _resolvedAddress is not null
            : SubQueueId.IsValidStandard(_selectedRegionGroup);

    private void UpdateAddOrSaveButtonState()
    {
        AddOrSaveButton.IsEnabled = HasValidFormEntry();
    }

    private SavedLocationProfile? BuildProfileFromForm()
    {
        string? customLabel = string.IsNullOrWhiteSpace(LabelTextBox.Text)
            ? null
            : LabelTextBox.Text.Trim();
        string id = _editingLocationId ?? Guid.NewGuid().ToString("N")[..12];

        bool isPrimary = _editingLocationId is not null
            ? (_settingsService.Current.SavedLocations.FirstOrDefault(
                x => string.Equals(x.Id, _editingLocationId, StringComparison.OrdinalIgnoreCase))?.IsPrimary ?? false)
            : (_settingsService.Current.SavedLocations.Count == 0);

        if (_editorMode == EditorRegionMode.KyivCity)
        {
            if (_resolvedAddress is null)
                return null;

            return new SavedLocationProfile(
                id,
                customLabel,
                "kyiv-city",
                _resolvedAddress.ResolvedQueue,
                _resolvedAddress.StreetId,
                _resolvedAddress.StreetName,
                _resolvedAddress.HouseId,
                _resolvedAddress.HouseName,
                IsPrimary: isPrimary,
                AddressDisplayMode: _selectedAddressDisplayMode);
        }

        if (!SubQueueId.IsValidStandard(_selectedRegionGroup))
            return null;

        string providerId = _editorMode == EditorRegionMode.Cherkasy ? "cherkasy" : "kyiv";
        return new SavedLocationProfile(
            id,
            customLabel,
            providerId,
            _selectedRegionGroup,
            IsPrimary: isPrimary);
    }

    private void Header_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void Window_OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }

    private void LabelTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingTextProgrammatically)
        {
            _hasTouchedEditor = true;
            if (_editorMode == EditorRegionMode.KyivCity && _resolvedAddress is not null)
            {
                ShowCityResolvedBanner();
            }
        }
    }

    private void PresetLabel_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Content is string preset)
        {
            LabelTextBox.Text = preset;
            LabelTextBox.CaretIndex = preset.Length;
            _hasTouchedEditor = true;
            if (_editorMode == EditorRegionMode.KyivCity && _resolvedAddress is not null)
            {
                ShowCityResolvedBanner();
            }
        }
    }

    private void DisplayModeBothButton_OnClick(object sender, RoutedEventArgs e) =>
        SelectCityAddressDisplayMode(CityAddressDisplayMode.AddressAndGroup);

    private void DisplayModeGroupButton_OnClick(object sender, RoutedEventArgs e) =>
        SelectCityAddressDisplayMode(CityAddressDisplayMode.GroupOnly);

    private void DisplayModeAddressButton_OnClick(object sender, RoutedEventArgs e) =>
        SelectCityAddressDisplayMode(CityAddressDisplayMode.AddressOnly);

    private void SelectCityAddressDisplayMode(CityAddressDisplayMode mode)
    {
        _selectedAddressDisplayMode = mode;
        _hasTouchedEditor = true;
        UpdateAddressDisplayModeUI();
        ShowCityResolvedBanner();
    }

    private void CityModeButton_OnClick(object sender, RoutedEventArgs e) => SetEditorMode(EditorRegionMode.KyivCity);

    private void RegionModeButton_OnClick(object sender, RoutedEventArgs e) => SetEditorMode(EditorRegionMode.KyivRegion, markTouched: true);

    private void CherkasyModeButton_OnClick(object sender, RoutedEventArgs e) => SetEditorMode(EditorRegionMode.Cherkasy, markTouched: true);

    private void CancelEditButton_OnClick(object sender, RoutedEventArgs e)
    {
        ResetEditorForm();
        ResultBanner.Visibility = Visibility.Collapsed;
    }

    private async void SavedLocationActivate_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string id })
            return;

        if (_settingsService.ActivateLocation(id))
        {
            RefreshSavedLocationsList();
            await _onLocationsChangedAsync();
        }
    }

    private void SavedLocationEdit_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string id })
            return;

        var loc = _settingsService.Current.SavedLocations.FirstOrDefault(
            x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        if (loc is null)
            return;

        _editingLocationId = loc.Id;
        EditorSectionTitle.Text = $"Редагування: {loc.ChipTitle}";
        CancelEditButton.Visibility = Visibility.Visible;
        AddOrSaveButton.Content = "Зберегти зміни";

        _isUpdatingTextProgrammatically = true;
        LabelTextBox.Text = loc.CustomLabel ?? string.Empty;
        _isUpdatingTextProgrammatically = false;

        if (loc.IsCityAddress)
        {
            _selectedStreet = new AddressLookupItem(loc.StreetId ?? 0, loc.StreetName ?? string.Empty);
            _selectedHouse = new AddressLookupItem(loc.HouseId ?? 0, loc.HouseName ?? string.Empty);
            _resolvedAddress = new SavedKyivAddress(
                loc.StreetId ?? 0,
                loc.StreetName ?? string.Empty,
                loc.HouseId ?? 0,
                loc.HouseName ?? string.Empty,
                loc.SubQueue);
            _selectedAddressDisplayMode = loc.AddressDisplayMode;

            _isUpdatingTextProgrammatically = true;
            StreetTextBox.Text = loc.StreetName ?? string.Empty;
            HouseTextBox.IsEnabled = true;
            HouseTextBox.Text = loc.HouseName ?? string.Empty;
            _isUpdatingTextProgrammatically = false;

            StreetListBox.Visibility = Visibility.Collapsed;
            HouseListBox.Visibility = Visibility.Collapsed;
            SetEditorMode(EditorRegionMode.KyivCity);
        }
        else
        {
            _selectedRegionGroup = SubQueueId.IsValidStandard(loc.SubQueue) ? loc.SubQueue : "5.1";
            UpdateRegionGroupButtonStyles();
            SetEditorMode(loc.IsCherkasy ? EditorRegionMode.Cherkasy : EditorRegionMode.KyivRegion);
        }
    }

    private async void SavedLocationDelete_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string id })
            return;

        if (string.Equals(_editingLocationId, id, StringComparison.OrdinalIgnoreCase))
        {
            ResetEditorForm();
        }

        if (_settingsService.RemoveLocation(id))
        {
            RefreshSavedLocationsList();
            await _onLocationsChangedAsync();
        }
    }

    private async void SavedLocationSetPrimary_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string id })
            return;

        if (_settingsService.SetPrimaryLocation(id, alsoActivate: true))
        {
            RefreshSavedLocationsList();
            await _onLocationsChangedAsync();
        }
    }

    private async void AddOrSaveButton_OnClick(object sender, RoutedEventArgs e)
    {
        var profile = BuildProfileFromForm();
        if (profile is null)
            return;

        bool wasEditing = _editingLocationId is not null;
        bool shouldActivate = !wasEditing && _settingsService.GetActiveLocation() is null;
        var saved = _settingsService.AddOrUpdateLocation(profile, setActive: shouldActivate);

        RefreshSavedLocationsList();
        ResetEditorForm();
        ShowSuccessBanner(wasEditing
            ? $"✓ Збережено зміни: {saved.MenuTitle}."
            : shouldActivate
                ? $"✓ Додано та активовано: {saved.MenuTitle}."
                : $"✓ Додано: {saved.MenuTitle} (основна група не змінилась).");

        await _onLocationsChangedAsync();
    }

    private async void DoneButton_OnClick(object sender, RoutedEventArgs e)
    {
        bool wasEditing = _editingLocationId is not null;
        bool shouldAutoSave = wasEditing ||
                              (_editorMode == EditorRegionMode.KyivCity && _resolvedAddress is not null) ||
                              (_editorMode != EditorRegionMode.KyivCity && _hasTouchedEditor);

        if (shouldAutoSave)
        {
            var profile = BuildProfileFromForm();
            if (profile is not null)
            {
                bool shouldActivate = !wasEditing && _settingsService.GetActiveLocation() is null;
                _settingsService.AddOrUpdateLocation(profile, setActive: shouldActivate);
                await _onLocationsChangedAsync();
            }
        }

        Close();
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void StreetTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically)
            return;

        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
        ResultBanner.Visibility = Visibility.Collapsed;

        HouseTextBox.IsEnabled = false;
        _isUpdatingTextProgrammatically = true;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;
        HouseListBox.Visibility = Visibility.Collapsed;
        HouseStatusText.Visibility = Visibility.Collapsed;

        _streetSearchCts?.Cancel();
        _streetSearchCts?.Dispose();
        _streetSearchCts = new CancellationTokenSource();
        var ct = _streetSearchCts.Token;

        string query = StreetTextBox.Text.Trim();
        if (query.Length < 2)
        {
            StreetListBox.Visibility = Visibility.Collapsed;
            StreetStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        StreetStatusText.Text = "Пошук вулиць...";
        StreetStatusText.Visibility = Visibility.Visible;

        try
        {
            await Task.Delay(220, ct);
            var streets = await _lookupClient.SearchStreetsAsync(query, ct);
            if (ct.IsCancellationRequested)
                return;

            if (streets.Count == 0)
            {
                StreetListBox.Visibility = Visibility.Collapsed;
                StreetStatusText.Text = "Вулицю не знайдено. Спробуйте іншу частину назви.";
                StreetStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                StreetStatusText.Visibility = Visibility.Collapsed;
                StreetListBox.ItemsSource = streets;
                StreetListBox.SelectedItem = null;
                StreetListBox.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer keystroke
        }
        catch (Exception ex)
        {
            StreetListBox.Visibility = Visibility.Collapsed;
            StreetStatusText.Text = $"Помилка пошуку: {ex.Message}";
            StreetStatusText.Visibility = Visibility.Visible;
        }
    }

    private async void StreetListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StreetListBox.SelectedItem is not AddressLookupItem street)
            return;

        _selectedStreet = street;
        _selectedHouse = null;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
        ResultBanner.Visibility = Visibility.Collapsed;

        _isUpdatingTextProgrammatically = true;
        StreetTextBox.Text = street.Value;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;

        StreetListBox.Visibility = Visibility.Collapsed;
        StreetStatusText.Visibility = Visibility.Collapsed;

        HouseTextBox.IsEnabled = true;
        HouseTextBox.Focus();

        await SearchHousesForSelectedStreetAsync(string.Empty);
    }

    private async void HouseTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically || _selectedStreet is null)
            return;

        _selectedHouse = null;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
        ResultBanner.Visibility = Visibility.Collapsed;

        await SearchHousesForSelectedStreetAsync(HouseTextBox.Text.Trim());
    }

    private async Task SearchHousesForSelectedStreetAsync(string houseQuery)
    {
        if (_selectedStreet is null)
            return;

        _houseSearchCts?.Cancel();
        _houseSearchCts?.Dispose();
        _houseSearchCts = new CancellationTokenSource();
        var ct = _houseSearchCts.Token;

        HouseStatusText.Text = "Завантаження будинків...";
        HouseStatusText.Visibility = Visibility.Visible;

        try
        {
            if (!string.IsNullOrEmpty(houseQuery))
            {
                await Task.Delay(180, ct);
            }

            var houses = await _lookupClient.SearchHousesAsync(_selectedStreet.Id, houseQuery, ct);
            if (ct.IsCancellationRequested)
                return;

            if (houses.Count == 0)
            {
                HouseListBox.Visibility = Visibility.Collapsed;
                HouseStatusText.Text = "Будинок не знайдено. Спробуйте ввести інший номер.";
                HouseStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                HouseStatusText.Visibility = Visibility.Collapsed;
                HouseListBox.ItemsSource = houses;
                HouseListBox.SelectedItem = null;
                HouseListBox.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer keystroke
        }
        catch (Exception ex)
        {
            HouseListBox.Visibility = Visibility.Collapsed;
            HouseStatusText.Text = $"Помилка завантаження будинків: {ex.Message}";
            HouseStatusText.Visibility = Visibility.Visible;
        }
    }

    private async void HouseListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_selectedStreet is null || HouseListBox.SelectedItem is not AddressLookupItem house)
            return;

        _selectedHouse = house;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();

        _isUpdatingTextProgrammatically = true;
        HouseTextBox.Text = house.Value;
        _isUpdatingTextProgrammatically = false;

        HouseListBox.Visibility = Visibility.Collapsed;
        HouseStatusText.Visibility = Visibility.Collapsed;

        _groupResolveCts?.Cancel();
        _groupResolveCts?.Dispose();
        _groupResolveCts = new CancellationTokenSource();
        var ct = _groupResolveCts.Token;

        ShowNeutralBanner("Визначення групи для обраної адреси...");

        try
        {
            var resolved = await _lookupClient.ResolveGroupAsync(_selectedStreet.Id, _selectedHouse.Id, ct);
            if (ct.IsCancellationRequested)
                return;

            if (resolved is null || !SubQueueId.IsValid(resolved.QueueCode))
            {
                ShowErrorBanner("Не вдалося визначити групу відключень для цього будинку.");
                return;
            }

            _resolvedAddress = new SavedKyivAddress(
                _selectedStreet.Id,
                _selectedStreet.Value,
                _selectedHouse.Id,
                _selectedHouse.Value,
                resolved.QueueCode);

            UpdateAddressDisplayModeUI();
            ShowCityResolvedBanner();
            UpdateAddOrSaveButtonState();
        }
        catch (OperationCanceledException)
        {
            // Ignored
        }
        catch (Exception ex)
        {
            ShowErrorBanner($"Помилка визначення групи: {ex.Message}");
        }
    }

    private void ShowSuccessBanner(string text)
    {
        ResultBanner.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x26, 0x22, 0xC5, 0x5E));
        ResultBanner.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x70, 0x22, 0xC5, 0x5E));
        ResultBannerText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xBB, 0xF7, 0xD0));
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void ShowNeutralBanner(string text)
    {
        ResultBanner.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0x38, 0xBD, 0xF8));
        ResultBanner.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x66, 0x38, 0xBD, 0xF8));
        ResultBannerText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xBA, 0xE6, 0xFD));
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void ShowErrorBanner(string text)
    {
        ResultBanner.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x2A, 0xEF, 0x44, 0x44));
        ResultBanner.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x75, 0xEF, 0x44, 0x44));
        ResultBannerText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFE, 0xCA, 0xCA));
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void DisposeResources()
    {
        _streetSearchCts?.Cancel();
        _streetSearchCts?.Dispose();
        _houseSearchCts?.Cancel();
        _houseSearchCts?.Dispose();
        _groupResolveCts?.Cancel();
        _groupResolveCts?.Dispose();
        _lookupClient.Dispose();
    }
}
