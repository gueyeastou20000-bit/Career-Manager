using Carreer_manager.Services.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Pages
{
    public sealed partial class AccountPage : Page
    {
        // Remplacer MockPasswordService par l'implémentation réelle quand elle existera.
        private readonly IPasswordService _passwords = new MockPasswordService();

        public AccountPage()
        {
            InitializeComponent();
            LoadUser();
        }

        private void LoadUser()
        {
            var user = App.CurrentUser.GetCurrentUser();
            NameBox.Text = user.FullName;
            EmailBox.Text = user.Email;
            RoleBox.Text = user.Role.ToString();
        }

        private void SaveNameButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                App.CurrentUser.UpdateFullName(NameBox.Text);
                NameStatus.Text = "Nom enregistré.";
            }
            catch (ArgumentException ex)
            {
                NameStatus.Text = ex.Message;
            }
        }

        private void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
        {
            var result = _passwords.ChangePassword(
                App.CurrentUser.CurrentUserId,
                CurrentPasswordBox.Password,
                NewPasswordBox.Password,
                ConfirmPasswordBox.Password);

            PasswordStatus.Text = result switch
            {
                PasswordChangeResult.Success => "Mot de passe validé (service de test : rien n'est enregistré).",
                PasswordChangeResult.WrongCurrentPassword => "Le mot de passe actuel est incorrect.",
                PasswordChangeResult.WeakPassword => "Le nouveau mot de passe doit contenir au moins 8 caractères.",
                PasswordChangeResult.Mismatch => "La confirmation ne correspond pas.",
                _ => "Une erreur est survenue."
            };

            if (result == PasswordChangeResult.Success)
            {
                CurrentPasswordBox.Password = string.Empty;
                NewPasswordBox.Password = string.Empty;
                ConfirmPasswordBox.Password = string.Empty;
            }
        }
    }
}