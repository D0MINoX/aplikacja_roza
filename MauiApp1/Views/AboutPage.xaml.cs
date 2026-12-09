namespace MauiApp1.Views
{
    /// <summary>
    /// Strona informacyjna „O aplikacji” prezentująca autorów projektu, źródła treści i oprawy audio/graficznej,
    /// podziękowania, wykaz wykorzystanych bibliotek Open Source oraz dane kontaktowe w układzie kafelków akordeonowych.
    /// </summary>
    public partial class AboutPage : ContentPage
    {
        /// <summary>
        /// Inicjalizuje nową instancję strony <see cref="AboutPage"/> oraz ustawia numer wersji aplikacji w karcie tytułowej.
        /// </summary>
        public AboutPage()
        {
            InitializeComponent();

            string version = string.IsNullOrWhiteSpace(AppInfo.Current.VersionString)
                ? "1.0"
                : AppInfo.Current.VersionString;
            VersionHeadingLabel.Text = $"Różańcowy Szlak — wersja {version}";
        }

        /// <summary>
        /// Obsługuje kliknięcie przycisku powrotu w nagłówku strony i cofa nawigację Shell do ekranu ustawień.
        /// </summary>
        /// <param name="sender">Obiekt przycisku <see cref="Button"/>, który wywołał zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
        private async void Back_Clicked(object sender, EventArgs e)
        {
            await Shell.Current.GoToAsync("..", false);
        }

        /// <summary>
        /// Obsługuje dotknięcie kafelka sekcji informacyjnej.
        /// Przełącza widoczność panelu szczegółów oraz płynnie obraca ikonę strzałki o 180 stopni.
        /// </summary>
        /// <param name="sender">Kontener <see cref="Border"/> klikniętego kafelka.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia elementu (<see cref="TappedEventArgs"/>).</param>
        private async void Section_Tapped(object sender, TappedEventArgs e)
        {
            if (sender is not Border border ||
                border.Content is not VerticalStackLayout rootStack ||
                rootStack.Children.Count < 2 ||
                rootStack.Children[1] is not VisualElement detailsPanel)
            {
                return;
            }

            bool expand = !detailsPanel.IsVisible;
            detailsPanel.IsVisible = expand;

            if (rootStack.Children[0] is Grid headerGrid &&
                headerGrid.Children.Count > 1 &&
                headerGrid.Children[1] is VisualElement chevron)
            {
                await chevron.RotateToAsync(expand ? 180 : 0, 160, Easing.CubicInOut);
            }
        }

        /// <summary>
        /// Otwiera domyślnego klienta poczty elektronicznej na urządzeniu z uzupełnionym adresem kontaktowym wsparcia technicznego.
        /// </summary>
        /// <param name="sender">Etykieta adresu e-mail wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
        private async void ContactEmail_Tapped(object sender, TappedEventArgs e)
        {
            try
            {
                await Launcher.Default.OpenAsync("mailto:jedrzejekdominik@gmail.com");
            }
            catch
            {
                // Ignoruj brak skonfigurowanego klienta poczty na urządzeniu
            }
        }
        private async void ContactEmail2_Tapped(object sender, TappedEventArgs e)
        {
            try
            {
                await Launcher.Default.OpenAsync("mailto:slawomir.bak.sb@gmail.com");
            }
            catch
            {
                // Ignoruj brak skonfigurowanego klienta poczty na urządzeniu
            }
        }
    }
}
