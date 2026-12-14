namespace MauiApp1.Controls;

/// <summary>
/// Niestandardowa kontrolka wielowierszowego pola edycji tekstu rozszerzająca standardowy komponent <see cref="Editor"/>.
/// Współpracuje z mapowaniem handlera w <see cref="MauiProgram"/>, umożliwiając ujednolicenie koloru dolnego podkreślenia z motywem aplikacji na platformie Android.
/// </summary>
public class MyEditor : Editor
{
    /// <summary>
    /// Właściwość powiązywalna definiująca kolor linii podkreślenia kontrolki wielowierszowej w formularzach wiadomości i rozważań.
    /// Umożliwia dynamiczne bindowanie koloru w plikach XAML z domyślną wartością rezerwową <see cref="Colors.Red"/>.
    /// </summary>
    public static readonly BindableProperty UnderlineColorProperty =
        BindableProperty.Create(
            nameof(UnderlineColor),
            typeof(Color),
            typeof(MyEditor),
            Colors.Red);

    /// <summary>
    /// Pobiera lub ustawia kolor linii podkreślenia wielowierszowego pola tekstowego wykorzystywany przez natywny handler platformowy.
    /// Wartość jest przechowywana w systemie właściwości powiązywalnych .NET MAUI za pośrednictwem <see cref="UnderlineColorProperty"/>.
    /// </summary>
    public Color UnderlineColor
    {
        get => (Color)GetValue(UnderlineColorProperty);
        set => SetValue(UnderlineColorProperty, value);
    }
}
