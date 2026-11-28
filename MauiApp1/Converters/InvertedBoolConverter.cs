using System.Globalization;

namespace MauiApp1.Converters
{
    /// <summary>
    /// Konwerter wartości implementujący interfejs <see cref="IValueConverter"/> na potrzeby wiązań danych w widokach XAML.
    /// Umożliwia sterowanie widocznością lub aktywnością kontrolek poprzez odwrócenie wartości logicznej bez tworzenia dodatkowych właściwości w modelach widoku.
    /// </summary>
    public class InvertedBoolConverter : IValueConverter
    {
        /// <summary>
        /// Przekształca przekazaną wartość logiczną na jej przeciwieństwo podczas aktualizacji elementu interfejsu użytkownika.
        /// Jeżeli przekazany obiekt nie jest typu <see cref="bool"/>, metoda bezpiecznie zwraca wartość domyślną <c>false</c>.
        /// </summary>
        /// <param name="value">Wartość źródłowa pochodząca z wiązania danych, oczekiwana jako typ <see cref="bool"/>.</param>
        /// <param name="targetType">Oczekiwany typ właściwości docelowej kontrolki XAML.</param>
        /// <param name="parameter">Opcjonalny parametr pomocniczy przekazany do konwertera w deklaracji wiązania.</param>
        /// <param name="culture">Informacje o kulturze językowej używane podczas konwersji wartości.</param>
        /// <returns>Zanegowana wartość logiczna (<c>true</c> dla <c>false</c> i odwrotnie) lub <c>false</c>, gdy wejście nie jest wartością logiczną.</returns>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool booleanValue)
            {
                return !booleanValue;
            }

            return false;
        }

        /// <summary>
        /// Obsługuje konwersję wsteczną z warstwy widoku do źródła danych w wiązaniach dwukierunkowych.
        /// Konwerter jest przeznaczony wyłącznie do wiązań jednokierunkowych, dlatego wywołanie tej metody zawsze zgłasza wyjątek <see cref="NotImplementedException"/>.
        /// </summary>
        /// <param name="value">Wartość pochodząca z kontrolki docelowej interfejsu użytkownika.</param>
        /// <param name="targetType">Typ właściwości źródłowej, do której miałaby nastąpić konwersja.</param>
        /// <param name="parameter">Opcjonalny parametr przekazany w wyrażeniu wiązania XAML.</param>
        /// <param name="culture">Informacje o kulturze językowej obowiązującej dla konwersji.</param>
        /// <returns>Metoda nie zwraca wartości, ponieważ rzuca wyjątek <see cref="NotImplementedException"/>.</returns>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
