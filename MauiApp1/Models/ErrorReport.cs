using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace MauiApp1.Models
{
    /// <summary>
    /// Model reprezentujący zgłoszenie błędu lub problemu technicznego przesłane przez użytkownika aplikacji i obsługiwane w panelu administratora.
    /// Implementuje <see cref="INotifyPropertyChanged"/>, co pozwala na dynamiczną zmianę statusu zgłoszenia (np. Nowe, Odebrane, Zamknięte) oraz przełączanie trybu edycji na liście zgłoszeń.
    /// </summary>
    public class ErrorReport : INotifyPropertyChanged
    {
        private string? _userPhone;
        private string _errorMessage = string.Empty;
        private string _status = "Nowe";
        private bool _isEditing;

        public int Id { get; set; }

        // Numer telefonu użytkownika (opcjonalne)
        public string? UserPhone
        {
            get => _userPhone;
            set
            {
                if (_userPhone != value)
                {
                    _userPhone = value;
                    OnPropertyChanged(nameof(UserPhone));
                }
            }
        }

        // Wiadomość błędu/zgłoszenia
        public string ErrorMessage
        {
            get => _errorMessage;
            set
            {
                if (_errorMessage != value)
                {
                    _errorMessage = value;
                    OnPropertyChanged(nameof(ErrorMessage));
                }
            }
        }

        // Status zgłoszenia błędu (np. Nowe, Odebrane, Zamknięte)
        public string Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged(nameof(Status));
                }
            }
        }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public string CreatedAtDisplay => CreatedAt == default
            ? "—"
            : CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");

        public string UserPhoneDisplay => string.IsNullOrWhiteSpace(UserPhone) ? "Brak numeru" : UserPhone;

        // Flaga trybu edycji danego zgłoszenia
        public bool IsEditing
        {
            get => _isEditing;
            set
            {
                if (_isEditing != value)
                {
                    _isEditing = value;
                    OnPropertyChanged(nameof(IsEditing));
                }
            }
        }

        public List<string> AvailableStatuses { get; set; } = new List<string>
        {
            "Nowe",
            "Odebrane",
            "Zamknięte"
        };

        // Implementacja interfejsu INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Powiadamia mechanizm wiązania danych .NET MAUI o zmianie wartości wskazanej właściwości zgłoszenia błędu.
        /// Umożliwia natychmiastową aktualizację widoku zarządzania błędami po zmianie treści, numeru telefonu lub statusu zgłoszenia.
        /// </summary>
        /// <param name="propertyName">Nazwa zmienionej właściwości modelu przekazywana do argumentów zdarzenia <see cref="PropertyChangedEventArgs"/>.</param>
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
