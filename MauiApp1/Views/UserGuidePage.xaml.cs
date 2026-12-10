using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views
{
    /// <summary>
    /// Strona instrukcji obsługi aplikacji („Jak działa aplikacja”) dostępna z poziomu ustawień.
    /// Prezentuje zagadnienia pomocy w formie zwijanych i rozwijanych kafelków akordeonowych oraz dopasowuje opis panelu administracyjnego do roli zalogowanego użytkownika.
    /// </summary>
    public partial class UserGuidePage : ContentPage
    {
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje nową instancję strony <see cref="UserGuidePage"/>, zapisuje referencję do serwisu uwierzytelniania i ładuje układ kafelków z pliku XAML.
        /// </summary>
        /// <param name="authService">Serwis uwierzytelniania przechowujący aktualny token JWT zalogowanego użytkownika.</param>
        public UserGuidePage(AuthService authService)
        {
            _authService = authService;
            InitializeComponent();
        }

        /// <summary>
        /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony instrukcji.
        /// Odczytuje rolę zalogowanego użytkownika z tokenu JWT i uwidacznia wyłącznie opis panelu administracyjnego odpowiadający jego poziomowi uprawnień.
        /// </summary>
        protected override void OnAppearing()
        {
            base.OnAppearing();

            int userRole = DecodeUserRole();
            AdminPanelAccessBlock.IsVisible = userRole is 0 or 1 or 2;
            ZelatorPanelsBlock.IsVisible = userRole == 2;
            ModeratorPanelsBlock.IsVisible = userRole == 1;
            AdminPanelsBlock.IsVisible = userRole == 0;
        }

        /// <summary>
        /// Odczytuje numer roli bieżącego użytkownika z aktywnego tokenu JWT w <see cref="AuthService"/>.
        /// W przypadku braku tokenu lub błędu parsowania zwraca wartość <c>4</c> (brak roli administracyjnej).
        /// </summary>
        /// <returns>Numer roli systemowej (0 = Administrator, 1 = Moderator parafialny / Główny Zelator, 2 = Zelator, 3 = Członek róży, 4 = Brak roli).</returns>
        private int DecodeUserRole()
        {
            if (string.IsNullOrEmpty(_authService.Token))
            {
                return 4;
            }

            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jsonToken = handler.ReadJwtToken(_authService.Token);
                var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
                return int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 4;
            }
            catch
            {
                return 4;
            }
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
