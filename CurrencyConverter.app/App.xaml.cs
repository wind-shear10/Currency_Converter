namespace CurrencyConverter.app;

public partial class App : Application
{
    private readonly MainPage _page;
    public App(MainPage page)
    {
        InitializeComponent();
        _page = page;
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_page) { Title = "Конвертер валют", Width = 740, Height = 560, MinimumWidth = 450, MinimumHeight = 460 };
}
