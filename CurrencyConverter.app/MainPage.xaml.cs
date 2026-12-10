using CurrencyConverter.core.ViewModels;

namespace CurrencyConverter.app;

public partial class MainPage : ContentPage
{
    private readonly ConverterViewModel _vm;
    private bool _ready;

    public MainPage(ConverterViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_ready) return;
        if (StateStore.Load() is { Rates.Currencies.Count: > 0 } saved) _vm.Restore(saved);
        _vm.StateChanged += () => StateStore.Save(_vm.Snapshot());
        _ready = true;
    }

    private async void OnApplyDate(object? sender, EventArgs e)
    {
        if (RateDatePicker.Date is not DateTime date || !ApplyDateButton.IsEnabled) return;
        ApplyDateButton.IsEnabled = false;
        try
        {
            await _vm.LoadRatesAsync(DateOnly.FromDateTime(date));
        }
        finally { ApplyDateButton.IsEnabled = true; }
    }

    private async void OnSourceTapped(object? sender, TappedEventArgs e) =>
        await Launcher.Default.TryOpenAsync(new Uri("https://www.cbr-xml-daily.ru/"));
}
