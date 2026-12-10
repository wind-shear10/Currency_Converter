using System.Text.Json;
using CurrencyConverter.core.ViewModels;

namespace CurrencyConverter.app;

internal static class StateStore
{
    private static string FileName => Path.Combine(FileSystem.AppDataDirectory, "converter.json");

    public static ConverterState? Load()
    {
        try { return JsonSerializer.Deserialize<ConverterState>(File.ReadAllText(FileName)); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(ConverterState? state)
    {
        if (state is null) return;
        try
        {
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(state));
            File.Move(FileName + ".tmp", FileName, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }
}
