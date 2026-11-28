namespace MauiApp1.Controls;

/// <summary>
/// Niestandardowa kontrolka wyboru godziny rozszerzająca wbudowany komponent <see cref="TimePicker"/>.
/// Wykorzystywana m.in. w ustawieniach codziennych przypomnień o modlitwie różańcowej, pozwalając dopasować kolor podkreślenia na platformie Android do motywu aplikacji.
/// </summary>
public class MyTimePicker : TimePicker
{
    /// <summary>
    /// Właściwość powiązywalna przechowująca kolor linii podkreślenia kontrolki wyboru godziny.
    /// Wspiera deklaratywne przypisywanie zasobów kolorystycznych w XAML z wartością domyślną <see cref="Colors.Red"/>.
    /// </summary>
    public static readonly BindableProperty UnderlineColorProperty =
        BindableProperty.Create(
            nameof(UnderlineColor),
            typeof(Color),
            typeof(MyTimePicker),
            Colors.Red);

    /// <summary>
    /// Pobiera lub ustawia kolor podkreślenia kontrolki wyboru czasu wykorzystywany podczas renderowania natywnego elementu interfejsu.
    /// Korzysta z mechanizmu <see cref="BindableObject"/> powiązanego z polem <see cref="UnderlineColorProperty"/>.
    /// </summary>
    public Color UnderlineColor
    {
        get => (Color)GetValue(UnderlineColorProperty);
        set => SetValue(UnderlineColorProperty, value);
    }
}
