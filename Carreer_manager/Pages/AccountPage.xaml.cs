using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Pages
{
    public sealed partial class AccountPage : Page
    {
        public AccountPage()
        {
            InitializeComponent();
            LoadUser();
        }

        private void LoadUser()
        {
            var user = App.SessionService.CurrentUser
                ?? throw new InvalidOperationException("Une session authentifiée est requise.");
            NameBox.Text = user.FullName;
            EmailBox.Text = user.Email;
            RoleBox.Text = user.Role.ToString();
        }

        private async void SaveNameButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await App.Users.UpdateFullNameAsync(App.SettingsUserId, NameBox.Text);
                await App.SessionService.ValidateCurrentSessionAsync();
                LoadUser();
                NameStatus.Text = "Nom enregistré.";
            }
            catch (ArgumentException ex)
            {
                NameStatus.Text = ex.Message;
            }
        }

        private async void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
        {
            var result = await App.AuthService.ChangePasswordAsync(
                App.SettingsUserId,
                CurrentPasswordBox.Password,
                NewPasswordBox.Password,
                ConfirmPasswordBox.Password);

            PasswordStatus.Text = result.Message ?? (result.Success
                ? "Mot de passe mis à jour."
                : "Le mot de passe n'a pas pu être modifié.");

            if (result.Success)
            {
                CurrentPasswordBox.Password = string.Empty;
                NewPasswordBox.Password = string.Empty;
                ConfirmPasswordBox.Password = string.Empty;
            }
        }
    }
}
