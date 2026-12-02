using System.Net.Http.Headers;

namespace MauiApp1.Services
{
    /// <summary>
    /// Współdzielony, wątkowo bezpieczny magazyn bieżącego tokenu JWT w pamięci procesu.
    /// Umożliwia <see cref="AuthHeaderHandler"/> dołączanie nagłówka <c>Authorization</c> do każdego żądania HTTP bez cyklicznej zależności z <see cref="AuthService"/>.
    /// </summary>
    public sealed class AuthTokenStore
    {
        private volatile string? _token;

        /// <summary>
        /// Aktualny token JWT zalogowanego użytkownika lub <c>null</c>, gdy sesja jest nieaktywna.
        /// </summary>
        public string? Token
        {
            get => _token;
            set => _token = value;
        }
    }

    /// <summary>
    /// Handler HTTP (<see cref="DelegatingHandler"/>) dołączający nagłówek <c>Authorization: Bearer</c> indywidualnie do każdego wychodzącego obiektu <see cref="HttpRequestMessage"/>.
    /// Eliminuje wyścigi (race conditions) wynikające z mutowania współdzielonej kolekcji <c>DefaultRequestHeaders</c> na singletonie <see cref="HttpClient"/>.
    /// </summary>
    public sealed class AuthHeaderHandler : DelegatingHandler
    {
        private readonly AuthTokenStore _tokenStore;

        /// <summary>
        /// Inicjalizuje nową instancję handlera z podanym magazynem tokenów sesji.
        /// </summary>
        /// <param name="tokenStore">Współdzielony magazyn przechowujący aktywny token JWT.</param>
        public AuthHeaderHandler(AuthTokenStore tokenStore)
        {
            _tokenStore = tokenStore;
        }

        /// <summary>
        /// Przechwytuje każde wychodzące żądanie HTTP i – jeśli użytkownik jest zalogowany – ustawia nagłówek <c>Authorization</c> wyłącznie na tym żądaniu.
        /// </summary>
        /// <param name="request">Wychodzące żądanie HTTP.</param>
        /// <param name="cancellationToken">Token anulowania operacji sieciowej.</param>
        /// <returns>Odpowiedź HTTP zwrócona przez kolejny handler w potoku.</returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? token = _tokenStore.Token;
            if (!string.IsNullOrEmpty(token) && request.Headers.Authorization == null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
