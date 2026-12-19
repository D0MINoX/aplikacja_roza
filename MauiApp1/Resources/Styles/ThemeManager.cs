using MauiApp1;
using MauiApp1.Resources.Styles;
using MauiApp1.Services;

/// <summary>
/// Statyczny menedżer motywów wizualnych aplikacji „Różańcowy Szlak”.
/// Odpowiada za dynamiczne przełączanie palety barw powiązanej z wybraną częścią różańca
/// (Radosne, Światła, Bolesne, Chwalebne) oraz globalnego trybu jasnego i ciemnego.
/// </summary>
public static class ThemeManager
{
    private const string ThemeKey = "app_theme";
    private const string MainThemeKey = "app_main_theme";

    /// <summary>
    /// Wczytuje z pamięci lokalnej urządzenia (<see cref="Preferences"/>) ostatnio wybraną część różańca
    /// oraz tryb jasny/ciemny, a następnie aplikuje oba motywy przy starcie aplikacji.
    /// </summary>
    public static void ApplySavedTheme()
    {
        string themeName = Preferences.Get(ThemeKey, "Radosne");
        if (RosaryCycle.HasRestorableMystery(DateTime.Today) &&
            MainPage.FindPartForMystery(RosaryCycle.SavedMystery) is { } restoredPart)
        {
            themeName = restoredPart;
        }

        bool mainThemeName = Preferences.Get(MainThemeKey, false);
        ApplyTheme(themeName);
        ApplyMainTheme(mainThemeName);
    }

    /// <summary>
    /// Zapisuje nazwę wybranego motywu części różańca w preferencjach użytkownika
    /// i natychmiast aktualizuje kolory interfejsu w całej aplikacji.
    /// </summary>
    /// <param name="themeName">Nazwa części różańca określająca paletę kolorów („Radosne”, „Światła”, „Bolesne” lub „Chwalebne”).</param>
    public static void SetTheme(string themeName)
    {
        Preferences.Set(ThemeKey, themeName);
        ApplyTheme(themeName);
    }

    /// <summary>
    /// Podmienia aktywny słownik zasobów kolorystycznych części różańca w kolekcji <c>MergedDictionaries</c> aplikacji.
    /// Jeżeli wskazany motyw jest już załadowany, metoda kończy działanie bez ponownego przeładowywania zasobów.
    /// </summary>
    /// <param name="themeName">Nazwa docelowego motywu części różańca („Radosne”, „Światła”, „Bolesne” lub „Chwalebne”).</param>
    public static void ApplyTheme(string themeName)
    {
        ApplyTheme(Application.Current!.Resources, themeName);
    }

    /// <summary>
    /// Podmienia aktywny słownik zasobów kolorystycznych części różańca w przekazanym słowniku zasobów (np. lokalnym dla konkretnej strony).
    /// Pozwala na zmianę kolorystyki pojedynczego widoku bez modyfikowania globalnych zasobów aplikacji i wpływania na poprzednią stronę w trakcie nawigacji.
    /// </summary>
    /// <param name="targetResources">Docelowy słownik zasobów, w którym ma zostać zastosowany motyw.</param>
    /// <param name="themeName">Nazwa docelowego motywu części różańca („Radosne”, „Światła”, „Bolesne” lub „Chwalebne”).</param>
    public static void ApplyTheme(ResourceDictionary targetResources, string themeName)
    {
        var merged = targetResources.MergedDictionaries;

        var currentTheme = merged.FirstOrDefault(d =>
            d is RadosneTheme ||
            d is BolesneTheme ||
            d is ChwalebneTheme ||
            d is SwiatlaTheme);

        bool alreadyApplied = themeName switch
        {
            "Chwalebne" => currentTheme is ChwalebneTheme,
            "Bolesne" => currentTheme is BolesneTheme,
            "Światła" => currentTheme is SwiatlaTheme,
            _ => currentTheme is RadosneTheme
        };

        if (alreadyApplied)
        {
            return;
        }

        if (currentTheme != null)
        {
            merged.Remove(currentTheme);
        }

        switch (themeName)
        {
            case "Chwalebne":
                merged.Add(new ChwalebneTheme());
                break;

            case "Bolesne":
                merged.Add(new BolesneTheme());
                break;

            case "Światła":
                merged.Add(new SwiatlaTheme());
                break;

            case "Radosne":
            default:
                merged.Add(new RadosneTheme());
                break;
        }
    }

    /// <summary>
    /// Przełącza główny motyw tła i tekstów pomiędzy trybem jasnym a ciemnym,
    /// zapisuje nową wartość w preferencjach i odświeża wygląd wszystkich ekranów.
    /// </summary>
    public static void SetMainTheme()
    {
        bool mainThemeName = Preferences.Get(MainThemeKey, false);
        Preferences.Set(MainThemeKey, !mainThemeName);
        ApplyMainTheme(!mainThemeName);
    }

    /// <summary>
    /// Aktywuje słownik zasobów trybu jasnego (<see cref="LightTheme"/>) lub ciemnego (<see cref="DarkTheme"/>)
    /// oraz synchronizuje właściwość <see cref="Application.UserAppTheme"/>, aby natywne kontrolki systemowe
    /// (np. pola tekstowe <c>Entry</c>, <c>Editor</c> i listy wyboru <c>Picker</c>) używały spójnego tła na każdym urządzeniu.
    /// </summary>
    /// <param name="mainThemeName">Wartość <c>true</c> włącza tryb ciemny; wartość <c>false</c> włącza tryb jasny.</param>
    public static void ApplyMainTheme(bool mainThemeName)
    {
        Application.Current!.UserAppTheme = mainThemeName ? AppTheme.Dark : AppTheme.Light;

        var merged = Application.Current.Resources.MergedDictionaries;

        var currentTheme = merged.FirstOrDefault(d =>
            d is LightTheme ||
            d is DarkTheme);

        if (currentTheme != null)
        {
            merged.Remove(currentTheme);
        }

        switch (mainThemeName)
        {
            case true:
                merged.Add(new DarkTheme());
                break;

            case false:
            default:
                merged.Add(new LightTheme());
                break;
        }
    }
}
