using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CurrencyConverter.core.Models;
using CurrencyConverter.core.Services;

namespace CurrencyConverter.core.ViewModels;

public record ConverterState(DateOnly SelectedDate, DailyRates Rates, string From, string To,
    string LeftText, string RightText, bool EditingRight);

public partial class ConverterViewModel(IRatesService ratesService) : ObservableObject
{
    private static readonly CurrencyRate Ruble = new("RUB", "Российский рубль", 1, 1m);
    private DailyRates? _rates;
    private bool _updating, _editingRight;
    private int _request;
    public event Action? StateChanged;

    [ObservableProperty] private DateTime _selectedDate = DateTime.Today;
    [ObservableProperty] private IReadOnlyList<CurrencyRate> _currencies = Array.Empty<CurrencyRate>();
    [ObservableProperty] private CurrencyRate? _sourceCurrency;
    [ObservableProperty] private CurrencyRate? _targetCurrency;
    [ObservableProperty] private string _leftText = "1";
    [ObservableProperty] private string _rightText = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _rateLabel = "";
    public decimal SourceAmount { get => Parse(LeftText) ?? 0; set => LeftText = Format(value); }
    public decimal? TargetAmount => Parse(RightText);
    public DateTime Today => DateTime.Today;

    partial void OnLeftTextChanged(string value) => AmountChanged(false);
    partial void OnRightTextChanged(string value) => AmountChanged(true);
    partial void OnSourceCurrencyChanged(CurrencyRate? value) => Recalculate();
    partial void OnTargetCurrencyChanged(CurrencyRate? value) => Recalculate();

    private void AmountChanged(bool right)
    {
        if (_updating) return;
        _editingRight = right;
        Recalculate();
    }
    
    private void Recalculate()
    {
        if (_updating) return;
        _updating = true;
        try
        {
            var amount = Parse(_editingRight ? RightText : LeftText);
            var from = _editingRight ? TargetCurrency : SourceCurrency;
            var to = _editingRight ? SourceCurrency : TargetCurrency;
            string output = "";
            if (amount.HasValue && from is not null && to is not null)
            {
                try { output = Format(amount.Value * from.RublesPerUnit / to.RublesPerUnit); }
                catch (OverflowException) { output = ""; }
            }
            if (_editingRight) LeftText = output;
            else RightText = output;
        }
        finally { _updating = false; }
        OnPropertyChanged(nameof(SourceAmount));
        OnPropertyChanged(nameof(TargetAmount));
        StateChanged?.Invoke();
    }

    private static decimal? Parse(string? text) =>
        decimal.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var value) ? value : null;
    private static string Format(decimal value) => value.ToString("0.##########", CultureInfo.CurrentCulture);

    public async Task LoadRatesAsync(DateOnly date)
    {
        int request = ++_request;
        SelectedDate = date.ToDateTime(TimeOnly.MinValue);
        Status = "Загрузка курсов…";
        try
        {
            var rates = await ratesService.GetRatesAsync(RateDates.ForRequest(date));
            // Медленный ответ для предыдущей даты не должен заменить новый.
            if (request != _request) return;
            Apply(rates, SourceCurrency?.Code ?? "USD", TargetCurrency?.Code ?? "RUB");
            Status = "";
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidDataException or System.Text.Json.JsonException)
        {
            if (request != _request) return;
            Status = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound }
                ? "За выбранную дату и 30 предыдущих дней курсов нет."
                : "Не удалось получить курсы. Проверьте подключение и локальный сервер.";
            if (_rates is not null) Status += " Показаны сохранённые курсы.";
            StateChanged?.Invoke();
        }
    }

    private void Apply(DailyRates rates, string from, string to)
    {
        _updating = true;
        _rates = rates;
        Currencies = rates.Currencies.Where(c => c.Code != "RUB").Append(Ruble).OrderBy(c => c.Code).ToList();
        SourceCurrency = Currencies.FirstOrDefault(c => c.Code == from) ?? Ruble;
        TargetCurrency = Currencies.FirstOrDefault(c => c.Code == to) ?? Ruble;
        RateLabel = RateDates.ForRequest(DateOnly.FromDateTime(SelectedDate)) == RateDates.Earliest
                    && rates.ActualDate <= RateDates.Earliest
            ? $"Курс на {RateDates.Earliest:dd.MM.yyyy} (публикация от {rates.ActualDate:dd.MM.yyyy})"
            : $"Курс на {rates.ActualDate:dd.MM.yyyy}";
        _updating = false;
        Recalculate();
    }

    public ConverterState? Snapshot() => _rates is null ? null :
        new(DateOnly.FromDateTime(SelectedDate), _rates, SourceCurrency?.Code ?? "USD",
            TargetCurrency?.Code ?? "RUB", LeftText, RightText, _editingRight);

    public void Restore(ConverterState state)
    {
        _updating = true;
        SelectedDate = state.SelectedDate.ToDateTime(TimeOnly.MinValue);
        LeftText = state.LeftText;
        RightText = state.RightText;
        _editingRight = state.EditingRight;
        Apply(state.Rates, state.From, state.To);
    }
}
