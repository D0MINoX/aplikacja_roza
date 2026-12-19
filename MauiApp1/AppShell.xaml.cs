using MauiApp1.Views;

namespace MauiApp1
{
    /// <summary>
    /// Główna powłoka nawigacyjna aplikacji oparta na mechanizmie .NET MAUI Shell.
    /// Definiuje hierarchię stron startowych oraz centralny rejestr tras umożliwiających nawigację URI pomiędzy modułami rozważań, róż różańcowych i panelu administratora.
    /// </summary>
    public partial class AppShell : Shell
    {
        /// <summary>
        /// Inicjalizuje powłokę nawigacyjną aplikacji i ładuje jej strukturę wizualną z pliku XAML.
        /// Rejestruje wszystkie trasy nawigacyjne dla widoków logowania, profilu, rozważań różańcowych, zarządzania różami, parafiami oraz zgłoszeniami błędów.
        /// </summary>
        public AppShell()
        {
            InitializeComponent();

            Routing.RegisterRoute("MyRosaryGroup", typeof(MyRosaryPage));

            Routing.RegisterRoute("Login", typeof(LoginPage));
            Routing.RegisterRoute("LoginRequired", typeof(LoginRequiredPage));

            Routing.RegisterRoute("Settings", typeof(SettingsPage));
            Routing.RegisterRoute(nameof(UserGuidePage), typeof(UserGuidePage));
            Routing.RegisterRoute(nameof(AboutPage), typeof(AboutPage));

            Routing.RegisterRoute("FullMeditation", typeof(FullMeditationPage));
            Routing.RegisterRoute("Profile", typeof(ProfilePage));
            Routing.RegisterRoute("SelectParish", typeof(SelectParish));
            Routing.RegisterRoute("JoinRosary", typeof(JoinRosaryPage));
            Routing.RegisterRoute("Register", typeof(RegisterPage));
            Routing.RegisterRoute("AdminPage", typeof(AdminPage));
            Routing.RegisterRoute("RosaryMenagement", typeof(RosaryMenagementPage));
            Routing.RegisterRoute("UserVerification", typeof(UserVerificationPage));
            Routing.RegisterRoute("AdminRosaries", typeof(AdminRosariesPage));
            Routing.RegisterRoute("RosaryAdd", typeof(RosaryAddPage));
            Routing.RegisterRoute("MeditationAdd", typeof(MeditationAddPage));
            Routing.RegisterRoute("MeditationAudioUpload", typeof(MeditationAudioUploadPage));
            Routing.RegisterRoute("ChangeUserPrivilagies", typeof(ChangeUserPrivilagiesPage));
            Routing.RegisterRoute("Messages", typeof(MessagesPage));
            Routing.RegisterRoute("LeaderChat", typeof(LeaderChatPage));
            Routing.RegisterRoute("MyRosariesList", typeof(MyRosariesListPage));
            Routing.RegisterRoute("ParishAdd", typeof(ParishAddPage));
            Routing.RegisterRoute("ParishIntentions", typeof(ParishIntentionsPage));
            Routing.RegisterRoute("AgreementsMenagement", typeof(AgreementsMenagementPage));
            Routing.RegisterRoute("ExternalNumbersMenagement", typeof(ExternalNumbersMenagementPage));
            Routing.RegisterRoute("ExternalNumbers", typeof(ExternalNumbersPage));
            Routing.RegisterRoute("ErrorManagement", typeof(ErrorManagementPage));
            Routing.RegisterRoute("FullRosary", typeof(FullRosaryPage));

            Routing.RegisterRoute("ReportBug", typeof(ReportBugPage));
        }
    }
}
