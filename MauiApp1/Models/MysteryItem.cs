using System;
using System.Collections.Generic;
using System.Text;

namespace MauiApp1.Models
{
    /// <summary>
    /// Model pomocniczy reprezentujący pojedynczą tajemnicę różańcową w obrębie wybranej części różańca.
    /// Łączy skróconą etykietę wyświetlaną na przyciskach nawigacyjnych z pełną nazwą tajemnicy używaną podczas prezentacji i pobierania rozważań.
    /// </summary>
    public class MysteryItem
    {
        public string ShortLabel { get; set; }
        public string FullDescription { get; set; }

        /// <summary>
        /// Inicjalizuje nowy obiekt tajemnicy różańcowej na podstawie zwięzłej etykiety oraz pełnego tytułu tajemnicy.
        /// Stosowany przy budowaniu list tajemnic w widokach rozważań oraz odmawiania pełnego różańca.
        /// </summary>
        /// <param name="shortLabel">Krótka etykieta tajemnicy przeznaczona do wyświetlenia na kompaktowych elementach interfejsu.</param>
        /// <param name="fullDescription">Pełna, oficjalna nazwa tajemnicy różańcowej prezentowana użytkownikowi i przekazywana do zapytań API.</param>
        public MysteryItem(string shortLabel, string fullDescription)
        {
            ShortLabel = shortLabel;
            FullDescription = fullDescription;
        }
    }
}
