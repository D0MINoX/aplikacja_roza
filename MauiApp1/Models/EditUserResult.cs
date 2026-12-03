using System;
using System.Collections.Generic;
using System.Text;

namespace MauiApp1.Models
{
    public class EditUserResult()
    {
        public string Name { get; set; }
        public string Surname { get; set; }
        public string Email { get; set; }
        public int? ParishId { get; set; }
    }
}
