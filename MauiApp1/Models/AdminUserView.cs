using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MauiApp1.Models
{
    /// <summary>
    /// Model widoku użytkownika wykorzystywany w modułach administracyjnych do weryfikacji członków róż, zarządzania zelatorami oraz edycji ról i uprawnień SMS.
    /// Implementuje interfejs <see cref="INotifyPropertyChanged"/>, zapewniając natychmiastowe odświeżanie kafelków listy w interfejsie XAML podczas przełączania trybu edycji i zmiany ról.
    /// </summary>
    public class AdminUserView : INotifyPropertyChanged
    {
        public int MembershipId { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string UserEmail { get; set; }
        public string UserSurname { get; set; }
        public string? ParishName { get; set; }
        public string? RosaryName { get; set; }
        public bool IsAuthorized { get; set; }
        public int UserRole { get; set; }

        /// <summary>
        /// Określa, czy bieżący zalogowany operator (wyłącznie Administrator – rola 0) może trwale usunąć to konto z poziomu panelu.
        /// </summary>
        public bool CanDeleteUser { get; set; }

        private bool _userCanSendSMS;
        public bool UserCanSendSMS
        {
            get => _userCanSendSMS;
            set
            {
                _userCanSendSMS = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSendSmsText));
            }
        }

        private bool _isEditing;
        public bool IsEditing
        {
            get => _isEditing;
            set
            {
                _isEditing = value;
                OnPropertyChanged();
            }
        }

        private List<RoleOption> _availableRoles;
        public List<RoleOption> AvailableRoles
        {
            get => _availableRoles;
            set
            {
                _availableRoles = value;
                OnPropertyChanged();
            }
        }

        public string CanSendSmsText => UserCanSendSMS ? "Tak" : "Nie";
        public string FullNameDisplay => $"{UserName} {UserSurname}".Trim();
        public string VerificationStatusText => IsAuthorized ? "Zweryfikowany" : "Oczekuje";
        public bool HasParish => !string.IsNullOrWhiteSpace(ParishName);
        public bool HasRosary => !string.IsNullOrWhiteSpace(RosaryName);
        public bool HasNoParishOrRosary => !HasParish && !HasRosary;

        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Wyzwala zdarzenie <see cref="PropertyChanged"/>, informując powiązane kontrolki interfejsu użytkownika o zmianie wartości właściwości modelu.
        /// Dzięki atrybutowi <see cref="CallerMemberNameAttribute"/> automatycznie pobiera nazwę modyfikowanej właściwości bez konieczności ręcznego podawania jej w wywołaniu.
        /// </summary>
        /// <param name="name">Nazwa właściwości, której wartość uległa zmianie; uzupełniana automatycznie przez kompilator.</param>
        private void OnPropertyChanged([CallerMemberName] string name = "") =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public string UserRoleName => UserRole switch
        {
            0 => "Admin",
            1 => "Zelator główny",
            2 => "Zelator",
            3 => "Członek róży",
            4 => "Brak",
            _ => $"Rola {UserRole}"
        };

        private RoleOption _selectedRoleObject;
        public RoleOption SelectedRoleObject
        {
            get => _selectedRoleObject;
            set
            {
                if (_selectedRoleObject != value && value != null)
                {
                    _selectedRoleObject = value;
                    UserRole = value.Id; // Automatycznie aktualizuje numer ID dla bazy danych
                    OnPropertyChanged();
                }
            }
        }
    }
}
