namespace MauiApp1
{
    /// <summary>
    /// Główna klasa aplikacji .NET MAUI odpowiedzialna za inicjalizację zasobów interfejsu użytkownika oraz uruchomienie cyklu życia programu.
    /// Zapewnia wczytanie zapisanego motywu kolorystycznego dopasowanego do wybranej części różańca przed wyświetleniem pierwszego ekranu.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// Inicjalizuje główną instancję aplikacji oraz ładuje słowniki zasobów zdefiniowane w pliku XAML.
        /// Bezpośrednio po utworzeniu komponentów odczytuje z preferencji ostatnio używany motyw kolorystyczny i stosuje go globalnie za pomocą <see cref="ThemeManager"/>.
        /// </summary>
        public App()
        {
            InitializeComponent();
            ThemeManager.ApplySavedTheme();
        }

        /// <summary>
        /// Tworzy i konfiguruje główne okno aplikacji wyświetlane użytkownikowi podczas aktywacji programu na docelowej platformie.
        /// Osadza wewnątrz okna powłokę nawigacyjną <see cref="AppShell"/>, która odpowiada za routing pomiędzy widokami aplikacji różańcowej.
        /// </summary>
        /// <param name="activationState">Informacje o stanie aktywacji przekazane przez system operacyjny podczas uruchamiania lub wznawiania aplikacji.</param>
        /// <returns>Nowa instancja klasy <see cref="Window"/> z ustawioną stroną główną <see cref="AppShell"/>.</returns>
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}
