using CurrencyConverter.core.Models;
using CurrencyConverter.core.Services;
using CurrencyConverter.core.ViewModels;
using FluentAssertions;
using Moq;
using System.Net;

namespace CurrencyConverter.Tests;

[NonParallelizable]
public class ConverterViewModelTests
{
    private static readonly DateOnly Day = new(2026, 11, 27);
    private static CurrencyRate Dollar(decimal rate) => new("USD", "Доллар", 1, rate);
    private static CurrencyRate Euro(decimal rate) => new("EUR", "Евро", 1, rate);
    private readonly Mock<IRatesService> _service = new(MockBehavior.Strict);

    private DailyRates Reply(DateOnly requested, DateOnly actual, params CurrencyRate[] currencies)
    {
        var result = new DailyRates(actual, currencies);
        _service.Setup(s => s.GetRatesAsync(requested)).ReturnsAsync(result);
        return result;
    }

    private ConverterViewModel _vm = null!;

    [SetUp]
    public void SetUp()
    {
        _service.Reset();
        _vm = new ConverterViewModel(_service.Object);
    }

    [Test]
    public async Task LoadRequestsSelectedDateOnce()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _service.Verify(s => s.GetRatesAsync(Day), Times.Once);
    }

    [Test]
    public async Task LoadShowsActualPublicationDate()
    {
        Reply(Day, Day.AddDays(-1), Dollar(90));

        await _vm.LoadRatesAsync(Day);

        _vm.RateLabel.Should().Be("Курс на 26.11.2026");
    }

    [Test]
    public async Task LoadAddsRubleToAvailableCurrencies()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.Currencies.Select(c => c.Code).Should().ContainSingle(c => c == "RUB");
    }

    [Test]
    public async Task LoadClearsStatusAfterSuccess()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.Status.Should().BeEmpty();
    }

    [TestCase(90, 2, 180)]
    [TestCase(95, 2, 190)]
    public async Task LeftAmountConvertsDollarsToRubles(int rate, int amount, int expected)
    {
        Reply(Day, Day, Dollar(rate));
        await _vm.LoadRatesAsync(Day);

        _vm.SourceAmount = amount;

        _vm.TargetAmount.Should().Be(expected);
    }

    [TestCase(90, "270", 3)]
    [TestCase(75, "300", 4)]
    public async Task RightAmountConvertsRublesToDollars(int rate, string amount, int expected)
    {
        Reply(Day, Day, Dollar(rate));
        await _vm.LoadRatesAsync(Day);

        _vm.RightText = amount;

        _vm.SourceAmount.Should().Be(expected);
    }

    [TestCase("1,5")]
    [TestCase("1.5")]
    public async Task LeftInputAcceptsDecimalSeparator(string input)
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.LeftText = input;

        _vm.TargetAmount.Should().Be(135m);
    }

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("79228162514264337593543950335")]
    public async Task InvalidLeftInputClearsRightField(string input)
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.LeftText = input;

        _vm.RightText.Should().BeEmpty();
    }

    [Test]
    public async Task InvalidRightInputClearsLeftField()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.RightText = "abc";

        _vm.LeftText.Should().BeEmpty();
    }

    [Test]
    public async Task ChangingSourceUsesNewRate()
    {
        var eur = Euro(100);
        Reply(Day, Day, Dollar(90), eur);
        await _vm.LoadRatesAsync(Day);

        _vm.SourceCurrency = eur;

        _vm.TargetAmount.Should().Be(100m);
    }

    [Test]
    public async Task ChangingTargetUsesNewRate()
    {
        var eur = Euro(100);
        Reply(Day, Day, Dollar(90), eur);
        await _vm.LoadRatesAsync(Day);

        _vm.TargetCurrency = eur;

        _vm.TargetAmount.Should().Be(0.9m);
    }

    [Test]
    public async Task ChangingCurrencyPreservesRightInputDirection()
    {
        var eur = Euro(100);
        Reply(Day, Day, Dollar(90), eur);
        await _vm.LoadRatesAsync(Day);
        _vm.RightText = "900";

        _vm.SourceCurrency = eur;

        _vm.SourceAmount.Should().Be(9m);
    }

    [Test]
    public async Task ConversionAccountsForNominal()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);

        _vm.SourceCurrency = new CurrencyRate("JPY", "Иена", 100, 60m);

        _vm.TargetAmount.Should().Be(0.6m);
    }

    [Test]
    public async Task AmountChangeNotifiesStateListenerOnce()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);
        var notifications = 0;
        _vm.StateChanged += () => notifications++;

        _vm.LeftText = "5";

        notifications.Should().Be(1);
    }

    [Test]
    public async Task NotFoundExplainsMissingRates()
    {
        _service.Setup(s => s.GetRatesAsync(Day))
            .ThrowsAsync(new HttpRequestException(null, null, HttpStatusCode.NotFound));

        await _vm.LoadRatesAsync(Day);

        _vm.Status.Should().Contain("курсов нет");
    }

    [Test]
    public async Task NetworkFailureReportsConnectionIssue()
    {
        _service.Setup(s => s.GetRatesAsync(Day)).ThrowsAsync(new HttpRequestException());

        await _vm.LoadRatesAsync(Day);

        _vm.Status.Should().Contain("подключение");
    }

    [Test]
    public async Task FailedRefreshKeepsLoadedRate()
    {
        Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);
        _service.Setup(s => s.GetRatesAsync(Day)).ThrowsAsync(new HttpRequestException());

        await _vm.LoadRatesAsync(Day);

        _vm.TargetAmount.Should().Be(90m);
    }

    [Test]
    public async Task LateResponseDoesNotReplaceNewerRates()
    {
        var late = new TaskCompletionSource<DailyRates>(TaskCreationOptions.RunContinuationsAsynchronously);
        _service.Setup(s => s.GetRatesAsync(Day)).Returns(late.Task);
        var newer = Day.AddDays(1);
        Reply(newer, newer, Dollar(95));
        var pending = _vm.LoadRatesAsync(Day);
        await _vm.LoadRatesAsync(newer);

        late.SetResult(new DailyRates(Day, new[] { Dollar(90) }));
        await pending;

        _vm.RateLabel.Should().Be("Курс на 28.11.2026");
    }

    [Test]
    public void SnapshotWithoutRatesIsNull()
    {
        var state = _vm.Snapshot();

        state.Should().BeNull();
    }

    [Test]
    public async Task SnapshotCapturesCurrentSession()
    {
        var rates = Reply(Day, Day, Dollar(90));
        await _vm.LoadRatesAsync(Day);
        _vm.RightText = "180";

        var state = _vm.Snapshot();

        state.Should().Be(new ConverterState(Day, rates, "USD", "RUB", "2", "180", true));
    }

    [Test]
    public void RestoreSetsRequestedDate()
    {
        var state = new ConverterState(Day.AddDays(1), new DailyRates(Day, new[] { Euro(100) }), "EUR", "RUB", "", "300", true);

        _vm.Restore(state);

        _vm.SelectedDate.Should().Be(Day.AddDays(1).ToDateTime(TimeOnly.MinValue));
    }

    [Test]
    public void RestoreRecalculatesFromSavedRightField()
    {
        var state = new ConverterState(Day.AddDays(1), new DailyRates(Day, new[] { Euro(100) }), "EUR", "RUB", "", "300", true);

        _vm.Restore(state);

        _vm.SourceAmount.Should().Be(3m);
    }

    [Test]
    public void RestoreUsesRubleForUnavailableCurrency()
    {
        var rates = new DailyRates(Day, new[] { Euro(100) });
        var state = new ConverterState(Day, rates, "XYZ", "EUR", "1", "", false);

        _vm.Restore(state);

        _vm.SourceCurrency!.Code.Should().Be("RUB");
    }

    [TestCase(90, 95, 2, 190)]
    [TestCase(80, 70, 3, 210)]
    public async Task ReloadRecalculatesWithoutNewInput(int firstRate, int nextRate, int amount, int expected)
    {
        Reply(Day, Day, Dollar(firstRate));
        await _vm.LoadRatesAsync(Day);
        _vm.SourceAmount = amount;
        var nextDay = Day.AddDays(1);
        Reply(nextDay, nextDay, Dollar(nextRate));

        await _vm.LoadRatesAsync(nextDay);

        _vm.TargetAmount.Should().Be(expected);
    }
}
