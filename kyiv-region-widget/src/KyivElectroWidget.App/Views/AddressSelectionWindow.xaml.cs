using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KyivElectroWidget.App.Services;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Regions;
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

    private static readonly SolidColorBrush SelectedBtnBg = CreateFrozenBrush(0xFF, 0x25, 0x63, 0xEB);
    private static readonly SolidColorBrush SelectedBtnBorder = CreateFrozenBrush(0xFF, 0x60, 0xA5, 0xFA);
    private static readonly SolidColorBrush UnselectedQueueBtnBg = CreateFrozenBrush(0x20, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush UnselectedBtnBorder = CreateFrozenBrush(0x2E, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush UnselectedQueueBtnFg = CreateFrozenBrush(0xFF, 0xE5, 0xE7, 0xEB);
    private static readonly SolidColorBrush UnselectedModeBtnBg = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush UnselectedModeBtnFg = CreateFrozenBrush(0xFF, 0xD1, 0xD5, 0xDB);

    private static readonly SolidColorBrush ActiveDotBrush = CreateFrozenBrush(0xFF, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush InactiveDotBrush = CreateFrozenBrush(0xFF, 0x64, 0x74, 0x8B);
    private static readonly SolidColorBrush ActiveRowBg = CreateFrozenBrush(0x2C, 0x3B, 0x82, 0xF6);
    private static readonly SolidColorBrush InactiveRowBg = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush ActiveRowBorder = CreateFrozenBrush(0x88, 0x60, 0xA5, 0xFA);
    private static readonly SolidColorBrush InactiveRowBorder = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush PrimaryStarGoldBrush = CreateFrozenBrush(0xFF, 0xFB, 0xBF, 0x24);
    private static readonly SolidColorBrush SecondaryStarGrayBrush = CreateFrozenBrush(0xFF, 0x9C, 0xA3, 0xAF);

    private static readonly SolidColorBrush SuccessBannerBg = CreateFrozenBrush(0x26, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush SuccessBannerBorder = CreateFrozenBrush(0x70, 0x22, 0xC5, 0x5E);
    private static readonly SolidColorBrush SuccessBannerFg = CreateFrozenBrush(0xFF, 0xBB, 0xF7, 0xD0);
    private static readonly SolidColorBrush NeutralBannerBg = CreateFrozenBrush(0x22, 0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush NeutralBannerBorder = CreateFrozenBrush(0x66, 0x38, 0xBD, 0xF8);
    private static readonly SolidColorBrush NeutralBannerFg = CreateFrozenBrush(0xFF, 0xBA, 0xE6, 0xFD);
    private static readonly SolidColorBrush ErrorBannerBg = CreateFrozenBrush(0x2A, 0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush ErrorBannerBorder = CreateFrozenBrush(0x75, 0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush ErrorBannerFg = CreateFrozenBrush(0xFF, 0xFE, 0xCA, 0xCA);

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly SettingsService _settingsService;
    private readonly Func<Task> _onLocationsChangedAsync;
    private readonly KyivAddressLookupClient _lookupClient = new();
    private readonly Dictionary<string, System.Windows.Controls.Button> _queueButtons = new(StringComparer.Ordinal);

    private CancellationTokenSource? _citySearchCts;
    private CancellationTokenSource? _streetSearchCts;
    private CancellationTokenSource? _houseSearchCts;
    private CancellationTokenSource? _groupResolveCts;

    private bool _isUpdatingTextProgrammatically;
    private bool _isUpdatingRegionListProgrammatically;
    private bool _hasTouchedEditor;
    private string? _editingLocationId;

    private RegionDefinition _selectedRegion = RegionCatalog.GetById("kyiv-city");
    private bool _useAddressLookup = true;

    private AddressLookupItem? _selectedCity;
    private AddressLookupItem? _selectedStreet;
    private AddressLookupItem? _selectedHouse;
    private SavedKyivAddress? _resolvedAddress;
    private CityAddressDisplayMode _selectedAddressDisplayMode = CityAddressDisplayMode.AddressAndGroup;
    private string _selectedQueue = "1.1";

    public AddressSelectionWindow(SettingsService settingsService, Func<Task> onLocationsChangedAsync)
    {
        _settingsService = settingsService;
        _onLocationsChangedAsync = onLocationsChangedAsync;

        InitializeComponent();
        Closed += (_, _) => DisposeResources();

        var primary = _settingsService.EnsurePrimaryLocationInitialized();
        var initialRegion = RegionCatalog.GetById(primary.ProviderId);

        RegionListBox.ItemsSource = RegionCatalog.All;
        ApplySelectedRegion(initialRegion, useAddressLookup: initialRegion.YasnoAddress is not null, initialQueue: primary.SubQueue, markTouched: false);
        RefreshSavedLocationsList();
        _hasTouchedEditor = false;

        Loaded += (_, _) =>
        {
            Activate();
            LabelTextBox.Focus();
        };
    }

    private void ApplySelectedRegion(RegionDefinition region, bool useAddressLookup, string? initialQueue = null, bool markTouched = false)
    {
        _selectedRegion = region;
        RegionDropdownButton.Tag = region.PickerTitle;
        RegionDropdownPanel.Visibility = Visibility.Collapsed;

        bool supportsAddress = region.YasnoAddress is not null;
        _useAddressLookup = supportsAddress && useAddressLookup;

        if (!string.IsNullOrWhiteSpace(initialQueue) && RegionCatalog.IsValidQueueForRegion(region.ProviderId, initialQueue))
        {
            _selectedQueue = SubQueueId.Normalize(initialQueue);
        }
        else if (!RegionCatalog.IsValidQueueForRegion(region.ProviderId, _selectedQueue))
        {
            _selectedQueue = region.DefaultSubQueue;
        }

        if (markTouched)
        {
            _hasTouchedEditor = true;
        }

        BuildQueueButtonsForCurrentRegion();
        YasnoLookupModePanel.Visibility = supportsAddress ? Visibility.Visible : Visibility.Collapsed;
        UpdateLookupModePanels();
    }

    private void UpdateLookupModePanels()
    {
        bool supportsAddress = _selectedRegion.YasnoAddress is not null;
        bool showAddress = supportsAddress && _useAddressLookup;

        StyleModeButton(ByAddressModeButton, showAddress);
        StyleModeButton(ByGroupModeButton, !showAddress);

        CityAddressPanel.Visibility = showAddress ? Visibility.Visible : Visibility.Collapsed;
        RegionGroupPanel.Visibility = showAddress ? Visibility.Collapsed : Visibility.Visible;

        if (showAddress && _selectedRegion.YasnoAddress is { } yasno)
        {
            CityStepPanel.Visibility = yasno.HasCities ? Visibility.Visible : Visibility.Collapsed;
            StreetTextBox.IsEnabled = !yasno.HasCities || _selectedCity is not null;
            HouseTextBox.IsEnabled = _selectedStreet is not null;

            if (_resolvedAddress is not null)
            {
                ShowCityResolvedBanner();
            }
            else
            {
                ResultBanner.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            StandardQueuePromptText.Text = $"Оберіть {_selectedRegion.QueueUnitSingular.ToLowerInvariant()} — {_selectedRegion.DisplayName}:";
            ShowStandardQueuePreviewBanner();
        }

        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
    }

    private void BuildQueueButtonsForCurrentRegion()
    {
        RegionGroupsGrid.Children.Clear();
        _queueButtons.Clear();

        foreach (string queue in _selectedRegion.AvailableQueues)
        {
            string captured = queue;
            var btn = new System.Windows.Controls.Button
            {
                Content = queue,
                Margin = new Thickness(2.5),
                Height = 31,
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };

            btn.Template = CreateGroupButtonTemplate();
            btn.Click += (_, _) =>
            {
                _selectedQueue = captured;
                _hasTouchedEditor = true;
                UpdateQueueButtonStyles();
                ShowStandardQueuePreviewBanner();
                UpdateAddOrSaveButtonState();
            };

            _queueButtons[queue] = btn;
            RegionGroupsGrid.Children.Add(btn);
        }

        UpdateQueueButtonStyles();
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

    private void UpdateQueueButtonStyles()
    {
        foreach (var (queue, btn) in _queueButtons)
        {
            bool selected = string.Equals(queue, _selectedQueue, StringComparison.Ordinal);
            btn.Background = selected ? SelectedBtnBg : UnselectedQueueBtnBg;
            btn.BorderBrush = selected ? SelectedBtnBorder : UnselectedBtnBorder;
            btn.Foreground = selected ? System.Windows.Media.Brushes.White : UnselectedQueueBtnFg;
        }
    }

    private void ShowStandardQueuePreviewBanner()
    {
        ShowSuccessBanner($"✓ Обрано: {_selectedRegion.RegionName} — {_selectedRegion.QueueUnitSingular} {_selectedQueue} ({_selectedRegion.OperatorName})");
    }

    private void StyleModeButton(System.Windows.Controls.Button button, bool isActive)
    {
        button.Background = isActive ? SelectedBtnBg : UnselectedModeBtnBg;
        button.BorderBrush = isActive ? SelectedBtnBorder : UnselectedBtnBorder;
        button.Foreground = isActive ? System.Windows.Media.Brushes.White : UnselectedModeBtnFg;
    }

    private void UpdateAddressDisplayModeUI()
    {
        bool show = _selectedRegion.YasnoAddress is not null && _useAddressLookup && _resolvedAddress is not null;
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
        string fullAddress = ShortAddressFormatter.FormatFullAddress(
            _resolvedAddress.StreetName,
            _resolvedAddress.HouseName,
            _resolvedAddress.CityName);
        string previewText = previewProfile is not null ? previewProfile.PopupHeaderTitle : fullAddress;

        ShowSuccessBanner(
            $"✓ Знайдено: {fullAddress} — Група {_resolvedAddress.ResolvedQueue}\n" +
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
                isActive ? ActiveDotBrush : InactiveDotBrush,
                isActive ? ActiveRowBg : InactiveRowBg,
                isActive ? ActiveRowBorder : InactiveRowBorder,
                isActive ? FontWeights.SemiBold : FontWeights.Normal,
                loc.IsPrimary ? "★" : "☆",
                loc.IsPrimary ? PrimaryStarGoldBrush : SecondaryStarGrayBrush,
                loc.IsPrimary ? "Основна група / адреса" : "Зробити основною"));
        }

        SavedLocationsList.ItemsSource = rows;
    }

    private void ClearAddressInputs()
    {
        _selectedCity = null;
        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        _selectedAddressDisplayMode = CityAddressDisplayMode.AddressAndGroup;

        _isUpdatingTextProgrammatically = true;
        CityTextBox.Text = string.Empty;
        StreetTextBox.Text = string.Empty;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;

        StreetTextBox.IsEnabled = _selectedRegion.YasnoAddress is not { HasCities: true };
        HouseTextBox.IsEnabled = false;
        CityListBox.Visibility = Visibility.Collapsed;
        CityStatusText.Visibility = Visibility.Collapsed;
        StreetListBox.Visibility = Visibility.Collapsed;
        StreetStatusText.Visibility = Visibility.Collapsed;
        HouseListBox.Visibility = Visibility.Collapsed;
        HouseStatusText.Visibility = Visibility.Collapsed;
    }

    private void ResetEditorForm()
    {
        _editingLocationId = null;
        _hasTouchedEditor = false;

        EditorSectionTitle.Text = "Додати адресу / локацію";
        CancelEditButton.Visibility = Visibility.Collapsed;
        AddOrSaveButton.Content = "+ Додати до списку";

        _isUpdatingTextProgrammatically = true;
        LabelTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;

        ClearAddressInputs();
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
    }

    private bool IsInAddressMode => _selectedRegion.YasnoAddress is not null && _useAddressLookup;

    private bool HasValidFormEntry() =>
        IsInAddressMode
            ? _resolvedAddress is not null
            : RegionCatalog.IsValidQueueForRegion(_selectedRegion.ProviderId, _selectedQueue);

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

        if (IsInAddressMode)
        {
            if (_resolvedAddress is null)
                return null;

            return new SavedLocationProfile(
                id,
                customLabel,
                _selectedRegion.ProviderId,
                _resolvedAddress.ResolvedQueue,
                _resolvedAddress.StreetId,
                _resolvedAddress.StreetName,
                _resolvedAddress.HouseId,
                _resolvedAddress.HouseName,
                IsPrimary: isPrimary,
                AddressDisplayMode: _selectedAddressDisplayMode,
                CityId: _resolvedAddress.CityId,
                CityName: _resolvedAddress.CityName);
        }

        if (!RegionCatalog.IsValidQueueForRegion(_selectedRegion.ProviderId, _selectedQueue))
            return null;

        return new SavedLocationProfile(
            id,
            customLabel,
            _selectedRegion.ProviderId,
            _selectedQueue,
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
            if (RegionDropdownPanel.Visibility == Visibility.Visible)
            {
                RegionDropdownPanel.Visibility = Visibility.Collapsed;
                return;
            }
            Close();
        }
    }

    private void RegionDropdownButton_OnClick(object sender, RoutedEventArgs e)
    {
        bool opening = RegionDropdownPanel.Visibility != Visibility.Visible;
        RegionDropdownPanel.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
        if (opening)
        {
            _isUpdatingTextProgrammatically = true;
            RegionSearchTextBox.Text = string.Empty;
            _isUpdatingTextProgrammatically = false;

            _isUpdatingRegionListProgrammatically = true;
            RegionListBox.ItemsSource = RegionCatalog.All;
            RegionListBox.SelectedItem = null;
            _isUpdatingRegionListProgrammatically = false;

            Dispatcher.BeginInvoke(
                () =>
                {
                    RegionSearchTextBox.Focus();
                    Keyboard.Focus(RegionSearchTextBox);
                },
                System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    private void RegionSearchTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically)
            return;

        string q = RegionSearchTextBox.Text.Trim();
        var items = string.IsNullOrEmpty(q)
            ? RegionCatalog.All
            : RegionCatalog.All
                .Where(r => r.RegionName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            r.OperatorName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            r.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            r.ShortBadgePrefix.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();

        _isUpdatingRegionListProgrammatically = true;
        RegionListBox.ItemsSource = items;
        RegionListBox.SelectedItem = null;
        _isUpdatingRegionListProgrammatically = false;
    }

    private void RegionSearchTextBox_OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && RegionListBox.Items.Count > 0 && RegionListBox.Items[0] is RegionDefinition first)
        {
            e.Handled = true;
            SelectRegionFromPicker(first);
        }
    }

    private void RegionListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingRegionListProgrammatically)
            return;

        if (RegionListBox.SelectedItem is not RegionDefinition picked)
            return;

        SelectRegionFromPicker(picked);
    }

    private void SelectRegionFromPicker(RegionDefinition picked)
    {
        bool regionChanged = !string.Equals(picked.ProviderId, _selectedRegion.ProviderId, StringComparison.OrdinalIgnoreCase);
        if (regionChanged)
        {
            ClearAddressInputs();
        }

        ApplySelectedRegion(picked, useAddressLookup: picked.YasnoAddress is not null, initialQueue: null, markTouched: true);
    }

    private void ByAddressModeButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_selectedRegion.YasnoAddress is null)
            return;

        _useAddressLookup = true;
        UpdateLookupModePanels();
    }

    private void ByGroupModeButton_OnClick(object sender, RoutedEventArgs e)
    {
        _useAddressLookup = false;
        _hasTouchedEditor = true;
        UpdateLookupModePanels();
    }

    private void LabelTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isUpdatingTextProgrammatically)
        {
            _hasTouchedEditor = true;
            if (IsInAddressMode && _resolvedAddress is not null)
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
            if (IsInAddressMode && _resolvedAddress is not null)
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

        var region = RegionCatalog.GetById(loc.ProviderId);
        _editingLocationId = loc.Id;
        EditorSectionTitle.Text = $"Редагування: {loc.ChipTitle}";
        CancelEditButton.Visibility = Visibility.Visible;
        AddOrSaveButton.Content = "Зберегти зміни";

        _isUpdatingTextProgrammatically = true;
        LabelTextBox.Text = loc.CustomLabel ?? string.Empty;
        _isUpdatingTextProgrammatically = false;

        ClearAddressInputs();

        if (loc.IsCityAddress && region.YasnoAddress is not null)
        {
            if (loc.CityId is > 0 && !string.IsNullOrWhiteSpace(loc.CityName))
            {
                _selectedCity = new AddressLookupItem(loc.CityId.Value, loc.CityName);
            }

            _selectedStreet = new AddressLookupItem(loc.StreetId ?? 0, loc.StreetName ?? string.Empty);
            _selectedHouse = new AddressLookupItem(loc.HouseId ?? 0, loc.HouseName ?? string.Empty);
            _resolvedAddress = new SavedKyivAddress(
                loc.StreetId ?? 0,
                loc.StreetName ?? string.Empty,
                loc.HouseId ?? 0,
                loc.HouseName ?? string.Empty,
                loc.SubQueue,
                loc.CityId,
                loc.CityName);
            _selectedAddressDisplayMode = loc.AddressDisplayMode;

            _isUpdatingTextProgrammatically = true;
            CityTextBox.Text = loc.CityName ?? string.Empty;
            StreetTextBox.Text = loc.StreetName ?? string.Empty;
            HouseTextBox.Text = loc.HouseName ?? string.Empty;
            _isUpdatingTextProgrammatically = false;

            ApplySelectedRegion(region, useAddressLookup: true, initialQueue: loc.SubQueue, markTouched: false);
        }
        else
        {
            ApplySelectedRegion(region, useAddressLookup: false, initialQueue: loc.SubQueue, markTouched: false);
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
                              (IsInAddressMode && _resolvedAddress is not null) ||
                              (!IsInAddressMode && _hasTouchedEditor);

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

    private async void CityTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically || _selectedRegion.YasnoAddress is not { HasCities: true } yasno)
            return;

        _selectedCity = null;
        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
        ResultBanner.Visibility = Visibility.Collapsed;

        StreetTextBox.IsEnabled = false;
        HouseTextBox.IsEnabled = false;
        _isUpdatingTextProgrammatically = true;
        StreetTextBox.Text = string.Empty;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;
        StreetListBox.Visibility = Visibility.Collapsed;
        StreetStatusText.Visibility = Visibility.Collapsed;
        HouseListBox.Visibility = Visibility.Collapsed;
        HouseStatusText.Visibility = Visibility.Collapsed;

        _citySearchCts?.Cancel();
        _citySearchCts?.Dispose();
        _citySearchCts = new CancellationTokenSource();
        var ct = _citySearchCts.Token;

        string query = CityTextBox.Text.Trim();
        if (query.Length < 2)
        {
            CityListBox.Visibility = Visibility.Collapsed;
            CityStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        CityStatusText.Text = "Пошук населеного пункту...";
        CityStatusText.Visibility = Visibility.Visible;

        try
        {
            await Task.Delay(220, ct);
            var cities = await _lookupClient.SearchCitiesAsync(yasno.RegionId, yasno.DsoId, query, ct);
            if (ct.IsCancellationRequested)
                return;

            if (cities.Count == 0)
            {
                CityListBox.Visibility = Visibility.Collapsed;
                CityStatusText.Text = "Населений пункт не знайдено. Спробуйте іншу частину назви.";
                CityStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                CityStatusText.Visibility = Visibility.Collapsed;
                CityListBox.ItemsSource = cities;
                CityListBox.SelectedItem = null;
                CityListBox.Visibility = Visibility.Visible;
            }
        }
        catch (OperationCanceledException)
        {
            // Ignored
        }
        catch (Exception ex)
        {
            CityListBox.Visibility = Visibility.Collapsed;
            CityStatusText.Text = $"Помилка пошуку: {ex.Message}";
            CityStatusText.Visibility = Visibility.Visible;
        }
    }

    private void CityListBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CityListBox.SelectedItem is not AddressLookupItem city)
            return;

        _selectedCity = city;
        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        UpdateAddressDisplayModeUI();
        UpdateAddOrSaveButtonState();
        ResultBanner.Visibility = Visibility.Collapsed;

        _isUpdatingTextProgrammatically = true;
        CityTextBox.Text = city.Value;
        StreetTextBox.Text = string.Empty;
        HouseTextBox.Text = string.Empty;
        _isUpdatingTextProgrammatically = false;

        CityListBox.Visibility = Visibility.Collapsed;
        CityStatusText.Visibility = Visibility.Collapsed;
        HouseTextBox.IsEnabled = false;

        StreetTextBox.IsEnabled = true;
        StreetTextBox.Focus();
    }

    private async void StreetTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically || _selectedRegion.YasnoAddress is not { } yasno)
            return;

        if (yasno.HasCities && _selectedCity is null)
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
            var streets = await _lookupClient.SearchStreetsAsync(yasno.RegionId, yasno.DsoId, _selectedCity?.Id, query, ct);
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
        if (_selectedStreet is null || _selectedRegion.YasnoAddress is not { } yasno)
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

            var houses = await _lookupClient.SearchHousesAsync(
                yasno.RegionId,
                yasno.DsoId,
                _selectedCity?.Id,
                _selectedStreet.Id,
                houseQuery,
                ct);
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
        if (_selectedStreet is null ||
            _selectedRegion.YasnoAddress is not { } yasno ||
            HouseListBox.SelectedItem is not AddressLookupItem house)
        {
            return;
        }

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
            var resolved = await _lookupClient.ResolveGroupAsync(
                yasno.RegionId,
                yasno.DsoId,
                _selectedCity?.Id,
                _selectedStreet.Id,
                _selectedHouse.Id,
                ct);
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
                resolved.QueueCode,
                _selectedCity?.Id,
                _selectedCity?.Value);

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
        ResultBanner.Background = SuccessBannerBg;
        ResultBanner.BorderBrush = SuccessBannerBorder;
        ResultBannerText.Foreground = SuccessBannerFg;
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void ShowNeutralBanner(string text)
    {
        ResultBanner.Background = NeutralBannerBg;
        ResultBanner.BorderBrush = NeutralBannerBorder;
        ResultBannerText.Foreground = NeutralBannerFg;
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void ShowErrorBanner(string text)
    {
        ResultBanner.Background = ErrorBannerBg;
        ResultBanner.BorderBrush = ErrorBannerBorder;
        ResultBannerText.Foreground = ErrorBannerFg;
        ResultBannerText.Text = text;
        ResultBanner.Visibility = Visibility.Visible;
    }

    private void DisposeResources()
    {
        _citySearchCts?.Cancel();
        _citySearchCts?.Dispose();
        _streetSearchCts?.Cancel();
        _streetSearchCts?.Dispose();
        _houseSearchCts?.Cancel();
        _houseSearchCts?.Dispose();
        _groupResolveCts?.Cancel();
        _groupResolveCts?.Dispose();
        _lookupClient.Dispose();
    }
}
