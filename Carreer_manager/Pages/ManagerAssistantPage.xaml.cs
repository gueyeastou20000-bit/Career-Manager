using Carreer_manager.Services.AI.Context;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Pages;

public sealed partial class ManagerAssistantPage : Page
{
    public ManagerAssistantPage() => InitializeComponent();

    private async void AnalyzeButton_Click(object sender, RoutedEventArgs e)
    {
        AnalyzeButton.IsEnabled = false;
        AnalyzeProgress.IsActive = true;
        AnalyzeProgress.Visibility = Visibility.Visible;
        StatusBar.IsOpen = false;
        AnswerText.Text = string.Empty;
        try
        {
            var result = await App.ManagerAiAnalysis.AnalyzeAsync(QuestionBox.Text);
            if (result.Status == AiContextStatus.Success)
            {
                AnswerText.Text = result.Answer;
                StatusBar.Severity = InfoBarSeverity.Success;
                StatusBar.Message = "Analyse terminée à partir des données autorisées.";
            }
            else
            {
                StatusBar.Severity = result.Status == AiContextStatus.Denied
                    ? InfoBarSeverity.Warning
                    : InfoBarSeverity.Error;
                StatusBar.Message = result.ReasonCode switch
                {
                    "manager_club_scope_missing" => "Aucun club n’est affecté à ce Manager.",
                    "invalid_request" => "Saisissez une question de 1 à 512 caractères.",
                    "provider_unavailable" => "Le service IA est indisponible : vérifiez la clé dans Paramètres > Intelligence artificielle et la connexion réseau.",
                    "access_denied" => "La session active ne dispose pas de l’accès Manager requis.",
                    _ => "L’analyse n’a pas pu être produite à partir des données disponibles."
                };
            }
            StatusBar.IsOpen = true;
        }
        catch
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = "L’analyse est indisponible pour le moment.";
            StatusBar.IsOpen = true;
        }
        finally
        {
            AnalyzeProgress.IsActive = false;
            AnalyzeProgress.Visibility = Visibility.Collapsed;
            AnalyzeButton.IsEnabled = true;
        }
    }
}
