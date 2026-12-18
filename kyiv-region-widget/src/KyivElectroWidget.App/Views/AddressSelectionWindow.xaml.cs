using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KyivElectroWidget.Core.Models;
using KyivElectroWidget.Core.Services;

namespace KyivElectroWidget.App.Views;

public partial class AddressSelectionWindow : Window
{
    private readonly KyivAddressLookupClient _lookupClient = new();

    private CancellationTokenSource? _streetSearchCts;
    private CancellationTokenSource? _houseSearchCts;
    private CancellationTokenSource? _groupResolveCts;

    private bool _isUpdatingTextProgrammatically;
    private AddressLookupItem? _selectedStreet;
    private AddressLookupItem? _selectedHouse;
    private SavedKyivAddress? _resolvedAddress;

    public SavedKyivAddress? ResultAddress { get; private set; }

    public AddressSelectionWindow(SavedKyivAddress? existingAddress = null)
    {
        InitializeComponent();
        Closed += (_, _) => DisposeResources();

        if (existingAddress is not null)
        {
            _isUpdatingTextProgrammatically = true;
            _selectedStreet = new AddressLookupItem(existingAddress.StreetId, existingAddress.StreetName);
            _selectedHouse = new AddressLookupItem(existingAddress.HouseId, existingAddress.HouseName);
            _resolvedAddress = existingAddress;

            StreetTextBox.Text = existingAddress.StreetName;
            HouseTextBox.IsEnabled = true;
            HouseTextBox.Text = existingAddress.HouseName;
            _isUpdatingTextProgrammatically = false;

            ShowSuccessBanner($"✓ Поточна адреса: {ShortAddressFormatter.FormatFullAddress(existingAddress.StreetName, existingAddress.HouseName)} — Група {existingAddress.ResolvedQueue}");
            ApplyButton.IsEnabled = true;
        }

        Loaded += (_, _) =>
        {
            Activate();
            StreetTextBox.Focus();
            StreetTextBox.CaretIndex = StreetTextBox.Text.Length;
        };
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
            DialogResult = false;
            Close();
        }
    }

    private async void StreetTextBox_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdatingTextProgrammatically)
            return;

        _selectedStreet = null;
        _selectedHouse = null;
        _resolvedAddress = null;
        ApplyButton.IsEnabled = false;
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
        ApplyButton.IsEnabled = false;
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
        ApplyButton.IsEnabled = false;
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
        ApplyButton.IsEnabled = false;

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

            ShowSuccessBanner($"✓ Знайдено: {ShortAddressFormatter.FormatFullAddress(_selectedStreet.Value, _selectedHouse.Value)} — Група {resolved.QueueCode}");
            ApplyButton.IsEnabled = true;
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

    private void ApplyButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_resolvedAddress is null)
            return;

        ResultAddress = _resolvedAddress;
        DialogResult = true;
        Close();
    }

    private void CancelButton_OnClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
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
