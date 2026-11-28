namespace MauiApp1.Controls;

/// <summary>
/// Niestandardowa kontrolka jednowierszowego pola tekstowego rozszerzająca standardowy komponent <see cref="Entry"/>.
/// Umożliwia spójne ostylowanie linii podkreślenia pól logowania, rejestracji i formularzy administracyjnych zgodnie z aktywnym motywem różańca na systemie Android.
/// </summary>
public class MyEntry : Entry
{
    /// <summary>
    /// Właściwość powiązywalna określająca kolor dolnego podkreślenia pola tekstowego w widokach XAML.
    /// Obsługuje dynamiczne zasoby motywu oraz wiązania danych z domyślnym kolorem <see cref="Colors.Red"/>.
    /// </summary>
    public static readonly BindableProperty UnderlineColorProperty =
        BindableProperty.Create(
            nameof(UnderlineColor),
            typeof(Color),
            typeof(MyEntry),
            Colors.Red);

    /// <summary>
    /// Pobiera lub ustawia kolor podkreślenia jednowierszowego pola tekstowego przekazywany do natywnego widoku Androida.
    /// Odczytuje i zapisuje bieżącą wartość w oparciu o definicję <see cref="UnderlineColorProperty"/>.
    /// </summary>
    public Color UnderlineColor
    {
        get => (Color)GetValue(UnderlineColorProperty);
        set => SetValue(UnderlineColorProperty, value);
    }
}
