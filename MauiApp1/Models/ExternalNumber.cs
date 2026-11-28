using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace MauiApp1.Models
{
    /// <summary>
    /// Model reprezentujący zewnętrznego członka róży różańcowej nieposiadającego konta w aplikacji, kontaktowanego poprzez wiadomości SMS.
    /// Przechowuje numer telefonu, opcjonalne dane osobowe oraz flagę trybu edycji wspieraną przez interfejs <see cref="INotifyPropertyChanged"/>.
    /// </summary>
    public class ExternalNumber : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public string PhoneNumber { get; set; }
        public string? Name { get; set; }
        public string? Surname { get; set; }
        public int RosaryId { get; set; }
        public DateTime CreatedAt { get; set; }

        private bool isEditing;
        public bool IsEditing
        {
            get => isEditing;
            set
            {
                if (isEditing != value)
                {
                    isEditing = value;
                    OnPropertyChanged();
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Wyzwala zdarzenie <see cref="PropertyChanged"/> w celu odświeżenia kontrolek XAML powiązanych z danym numerem zewnętrznym.
        /// Wykorzystuje <see cref="CallerMemberNameAttribute"/> do automatycznego określenia nazwy aktualizowanej właściwości (np. <see cref="IsEditing"/>).
        /// </summary>
        /// <param name="propertyName">Nazwa zmienionej właściwości modelu; domyślnie podstawiana przez kompilator w miejscu wywołania.</param>
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
