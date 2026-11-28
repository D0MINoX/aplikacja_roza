namespace MauiApp1.Views
{
    /// <summary>
    /// Strona instrukcji obsługi aplikacji („Jak używać aplikacji”) dostępna z poziomu ustawień.
    /// Prezentuje zagadnienia pomocy w formie zwijanych i rozwijanych kafelków akordeonowych.
    /// </summary>
    public partial class UserGuidePage : ContentPage
    {
        /// <summary>
        /// Inicjalizuje nową instancję strony <see cref="UserGuidePage"/> i ładuje układ kafelków z pliku XAML.
        /// </summary>
        public UserGuidePage()
        {
            InitializeComponent();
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
        /// Obsługuje dotknięcie kafelka z tytułem sekcji pomocy.
        /// Przełącza widoczność panelu ze szczegółową instrukcją oraz płynnie obraca ikonę strzałki o 180 stopni.
        /// </summary>
        /// <param name="sender">Kontener <see cref="Border"/> klikniętego kafelka instrukcji.</param>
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
    }
}
