using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages
{
    public sealed partial class SettingsPage : Page
    {
        private UserSettings _saved = null!;    // ce qui est enregistré en base
        private UserSettings _working = null!;  // ce que l'utilisateur est en train de modifier
        private bool _loading = true;

        public SettingsPage()
        {
            InitializeComponent();
            Load();
            LoadAiSettings();
        }

        // ---------- Intelligence artificielle (réglages de ce PC, enregistrés immédiatement) ----------

        private void LoadAiSettings()
        {
            AiModelCombo.ItemsSource = Services.AI.Configuration.AiModelCatalog.Recommended;
            string? modelId = App.AiSettings.GetModelId() ?? Services.AI.Configuration.AiModelCatalog.DefaultModelId;
            var match = Services.AI.Configuration.AiModelCatalog.Recommended
                .FirstOrDefault(m => string.Equals(m.Id, modelId, StringComparison.OrdinalIgnoreCase));
            if (match is not null) AiModelCombo.SelectedItem = match;
            else AiModelCombo.Text = modelId;
            RefreshAiStatus();
        }

        private void RefreshAiStatus(string? message = null, InfoBarSeverity? severity = null)
        {
            string? source = App.AiSettings.KeySource;
            AiKeyRemoveButton.IsEnabled = source == "fichier chiffré de ce PC";
            if (message is not null)
            {
                AiStatusBar.Severity = severity ?? InfoBarSeverity.Informational;
                AiStatusBar.Title = string.Empty;
                AiStatusBar.Message = message;
                return;
            }
            if (source is null)
            {
                AiStatusBar.Severity = InfoBarSeverity.Warning;
                AiStatusBar.Title = "IA non configurée";
                AiStatusBar.Message = "Collez une clé OpenRouter ci-dessous, ou lancez tools\\Set-AiKey.ps1 une fois sur ce PC.";
            }
            else
            {
                AiStatusBar.Severity = InfoBarSeverity.Success;
                AiStatusBar.Title = "IA prête";
                AiStatusBar.Message = $"Clé {App.AiSettings.GetMaskedKey()} ({source}). Modèle : " +
                    Services.AI.Configuration.AiModelCatalog.Describe(App.AiSettings.GetModelId() ?? Services.AI.Configuration.AiModelCatalog.DefaultModelId) + ".";
            }
        }

        private void AiKeySaveButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(AiKeyBox.Password))
                {
                    RefreshAiStatus("Collez d'abord la clé dans le champ.", InfoBarSeverity.Warning);
                    return;
                }
                App.AiSettings.SaveApiKey(AiKeyBox.Password);
                AiKeyBox.Password = string.Empty;
                RefreshAiStatus();
            }
            catch (Exception ex)
            {
                RefreshAiStatus("Clé non enregistrée : " + ex.Message, InfoBarSeverity.Error);
            }
        }

        private void AiKeyRemoveButton_Click(object sender, RoutedEventArgs e)
        {
            App.AiSettings.SaveApiKey(null);
            RefreshAiStatus();
        }

        private void AiModelSaveButton_Click(object sender, RoutedEventArgs e)
        {
            string? id = AiModelCombo.SelectedItem is Services.AI.Configuration.AiModelChoice choice
                ? choice.Id
                : AiModelCombo.Text?.Trim();
            if (!Services.AI.Configuration.AiModelCatalog.IsValidModelId(id))
            {
                RefreshAiStatus("Identifiant invalide. Format attendu : fournisseur/modele (ex. anthropic/claude-sonnet-5.5).", InfoBarSeverity.Error);
                return;
            }
            App.AiSettings.SaveModelId(id);
            RefreshAiStatus();
        }

        private async void AiTestButton_Click(object sender, RoutedEventArgs e)
        {
            AiTestButton.IsEnabled = false;
            AiTestProgress.IsActive = true;
            try
            {
                var response = await App.AiProvider.SendAsync(new Services.AI.Models.AiChatRequest(
                    new[] { new Services.AI.Models.AiChatMessage(Services.AI.Models.AiMessageRole.User,
                        "Réponds seulement : « Connexion OK » suivi du nom de ton modèle.") },
                    maxTokens: 40));
                RefreshAiStatus($"Réponse de {response.Model.Id} : {response.Content.Trim()}", InfoBarSeverity.Success);
            }
            catch (Services.AI.Abstractions.AiProviderException ex)
            {
                RefreshAiStatus(ex.Message, InfoBarSeverity.Error);
            }
            catch (Exception)
            {
                RefreshAiStatus("Le test a échoué (connexion réseau ?).", InfoBarSeverity.Error);
            }
            finally
            {
                AiTestProgress.IsActive = false;
                AiTestButton.IsEnabled = true;
            }
        }

        private void Load()
        {
            _saved = App.Settings.Get(App.SettingsUserId);
            _working = Clone(_saved);
            BindToControls();
        }

        private void BindToControls()
        {
            _loading = true;

            SelectByTag(ThemeCombo, _working.Theme.ToString());
            SelectByTag(AccentCombo, _working.AccentColor);
            SelectByTag(LanguageCombo, _working.Language);
            SelectByTag(StartPageCombo, _working.StartPage);
            NotificationsSwitch.IsOn = _working.NotificationsEnabled;
            FontScaleSlider.Value = Math.Round(_working.FontScale * 100);
            FontScaleText.Text = $"{FontScaleSlider.Value:0}%";

            _loading = false;
            UpdateState();
        }

        // ---------- Modifications ----------

        private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || ThemeCombo.SelectedItem is not ComboBoxItem item) return;
            _working.Theme = Enum.Parse<AppTheme>((string)item.Tag);
            Preview();
        }

        private void AccentCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || AccentCombo.SelectedItem is not ComboBoxItem item) return;
            _working.AccentColor = (string)item.Tag;
            Preview();
        }

        private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || LanguageCombo.SelectedItem is not ComboBoxItem item) return;
            _working.Language = (string)item.Tag;
            UpdateState();
        }

        private void StartPageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || StartPageCombo.SelectedItem is not ComboBoxItem item) return;
            _working.StartPage = (string)item.Tag;
            UpdateState();
        }

        private void FontScaleSlider_ValueChanged(
            object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _working.FontScale = Math.Round(FontScaleSlider.Value) / 100.0;
            FontScaleText.Text = $"{FontScaleSlider.Value:0}%";
            Preview();
        }

        private void NotificationsSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _working.NotificationsEnabled = NotificationsSwitch.IsOn;
            UpdateState();
        }

        // ---------- Boutons ----------

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            App.Settings.Save(_working);
            _saved = Clone(_working);
            UpdateState();
            StatusText.Text = "Paramètres enregistrés.";
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            _working = Clone(_saved);
            BindToControls();
            Preview();
        }

        private async void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = "Réinitialiser les paramètres ?",
                Content = "Tous les paramètres reviendront aux valeurs par défaut.",
                PrimaryButtonText = "Réinitialiser",
                CloseButtonText = "Annuler",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            _saved = App.Settings.Reset(App.SettingsUserId);
            _working = Clone(_saved);
            BindToControls();
            Preview();
            StatusText.Text = "Paramètres réinitialisés.";
        }

        private void AccountButton_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(AccountPage));
        }

        // Si on quitte la page sans enregistrer, on remet l'apparence enregistrée.
        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);

            if (IsDirty() && App.RootElement is { } root)
            {
                App.Theme.Apply(_saved, root);
            }
        }

        // ---------- Utilitaires ----------

        private void Preview()
        {
            if (App.RootElement is { } root)
            {
                App.Theme.Apply(_working, root);
            }
            UpdateState();
        }

        private void UpdateState()
        {
            bool dirty = IsDirty();
            SaveButton.IsEnabled = dirty;
            CancelButton.IsEnabled = dirty;
            StatusText.Text = dirty ? "Modifications non enregistrées." : string.Empty;
        }

        private bool IsDirty() =>
            _working.Theme != _saved.Theme ||
            _working.AccentColor != _saved.AccentColor ||
            _working.Language != _saved.Language ||
            _working.StartPage != _saved.StartPage ||
            _working.NotificationsEnabled != _saved.NotificationsEnabled ||
            Math.Abs(_working.FontScale - _saved.FontScale) > 0.001;

        private static UserSettings Clone(UserSettings s) => new()
        {
            UserId = s.UserId,
            Theme = s.Theme,
            AccentColor = s.AccentColor,
            FontScale = s.FontScale,
            Language = s.Language,
            NotificationsEnabled = s.NotificationsEnabled,
            StartPage = s.StartPage,
            UpdatedAt = s.UpdatedAt
        };

        private static void SelectByTag(ComboBox combo, string tag)
        {
            foreach (object o in combo.Items)
            {
                if (o is ComboBoxItem item && (item.Tag as string) == tag)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            combo.SelectedIndex = 0;
        }
    }
}
