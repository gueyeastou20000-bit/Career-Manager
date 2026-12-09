using System.Collections.ObjectModel;
using Carreer_manager.Components;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Football;
using Carreer_manager.Services.AI.Models;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;

namespace Carreer_manager.Pages;

/// <summary>Élément sélectionnable (joueur, match, compétition).</summary>
public sealed record AiPickItem(Guid Id, string Label, string Search);

/// <summary>Ouvre le centre IA directement sur un outil (ex. rapport d'un joueur depuis sa fiche).</summary>
public sealed record AiStudioRequest(string Mode, Guid? PlayerId = null, Guid? MatchId = null);

public sealed partial class AiStudioPage : Page
{
    private static readonly string[] Suggestions =
    {
        "Qui sont les 5 joueurs les plus décisifs par 90 minutes ?",
        "Quels jeunes de moins de 23 ans progressent le plus ?",
        "Quelle équipe a la meilleure attaque et pourquoi ?",
        "Quels défenseurs gagnent le plus de duels ?"
    };

    private readonly ObservableCollection<AiPickItem> _selectedPlayers = new();
    private readonly List<AiChatMessage> _history = new();
    private List<AiPickItem> _allPlayers = new();
    private IReadOnlyList<CompetitionDigest> _digests = Array.Empty<CompetitionDigest>();
    private string _mode = "Chat";
    private string _lastAnswer = string.Empty;
    private CancellationTokenSource? _cts;

    public AiStudioPage()
    {
        InitializeComponent();
        SuggestionList.ItemsSource = Suggestions;
        SelectedPlayersList.ItemsSource = _selectedPlayers;
        Loaded += (_, _) => LoadReferenceData();
        Unloaded += (_, _) => _cts?.Cancel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        UpdateModelText();
        if (e.Parameter is AiStudioRequest request)
        {
            SelectMode(request.Mode);
            if (request.PlayerId is Guid playerId)
                DispatcherQueue.TryEnqueue(() => AddPlayerById(playerId));
            if (request.MatchId is Guid matchId)
                DispatcherQueue.TryEnqueue(() => MatchCombo.SelectedItem = (MatchCombo.ItemsSource as IEnumerable<AiPickItem>)?.FirstOrDefault(m => m.Id == matchId));
        }
        else
        {
            ApplyMode("Chat");
        }

        if (!App.FootballAi.IsAllowed)
            ShowError("Les analyses IA sont réservées aux comptes du staff.");
        else if (!App.AiSettings.HasApiKey)
            ShowError("IA non configurée : ajoutez la clé OpenRouter dans Paramètres > Intelligence artificielle (bouton en haut à droite).");
    }

    private void LoadReferenceData()
    {
        try
        {
            var clubs = App.Clubs.GetAll().ToDictionary(c => c.Id, c => c.Name);
            _allPlayers = App.Players.GetAll()
                .Where(p => p.Status != ValidationStatus.Rejected)
                .OrderBy(p => p.FullName)
                .Select(p =>
                {
                    string club = p.ClubId is Guid id && clubs.TryGetValue(id, out string? n) ? n : p.CurrentClub;
                    string label = $"{p.FullName} · {p.PrimaryPosition} · {club}";
                    return new AiPickItem(p.Id, label, label.ToLowerInvariant());
                })
                .ToList();

            DateTimeOffset now = DateTimeOffset.Now;
            MatchCombo.ItemsSource = App.Matches.Search(new MatchSearchCriteria())
                .Where(m => m.Status != MatchStatus.Cancelled)
                .OrderBy(m => Math.Abs((m.KickoffAt - now).TotalDays))
                .Take(150)
                .OrderByDescending(m => m.KickoffAt)
                .Select(m => new AiPickItem(m.Id,
                    $"{m.KickoffAt:dd/MM/yyyy} · {m.HomeTeamName} {(m.HomeScore is null ? "vs" : $"{m.HomeScore}-{m.AwayScore}")} {m.AwayTeamName}" +
                    (m.Status == MatchStatus.Finished ? "  (après-match)" : "  (avant-match)"),
                    string.Empty))
                .ToList();

            _digests = App.FootballAi.GetCompetitionDigests();
            CompetitionCombo.ItemsSource = _digests
                .Select((d, i) => new AiPickItem(new Guid(i + 1, 0, 0, new byte[8]), $"{d.Name} — saison {d.Season}", string.Empty))
                .ToList();
            if (_digests.Count > 0) CompetitionCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            ShowError("Impossible de charger les données : " + ex.Message);
        }
    }

    // ------------------------------------------------------------------ Modes

    private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is string mode) ApplyMode(mode);
    }

    private void SelectMode(string mode)
    {
        foreach (SelectorBarItem item in ModeBar.Items)
            if (item.Tag as string == mode) { ModeBar.SelectedItem = item; break; }
        ApplyMode(mode);
    }

    private void ApplyMode(string mode)
    {
        _mode = mode;
        ChatPanel.Visibility = Show(mode == "Chat");
        PlayerPanel.Visibility = Show(mode is "Report" or "Compare");
        MatchCombo.Visibility = Show(mode == "Match");
        CompetitionCombo.Visibility = Show(mode == "Competition");
        FocusBox.Visibility = Show(mode != "Chat");
        RunPanel.Visibility = Show(mode != "Chat");
        ConversationPanel.Visibility = Show(mode == "Chat");
        ResultText.Visibility = Show(mode != "Chat");
        if (mode == "Report" && _selectedPlayers.Count > 1)
            while (_selectedPlayers.Count > 1) _selectedPlayers.RemoveAt(_selectedPlayers.Count - 1);

        (ModeDescription.Text, FocusBox.PlaceholderText, RunButtonText.Text) = mode switch
        {
            "Report" => ("Générez un rapport de scouting complet (profil, forces, axes de progrès, recommandation) à partir des stats, des matchs et des rapports existants.",
                         "Point d'attention (facultatif) : ex. « capacité à jouer en 4-3-3 »", "Générer le rapport"),
            "Compare" => ("Comparez 2 à 4 joueurs sur leurs statistiques par 90 minutes et obtenez un verdict argumenté.",
                          "Pour quel besoin ? (facultatif) : ex. « milieu box-to-box pour un pressing haut »", "Comparer"),
            "Match" => ("Avant un match : forme, forces, joueurs à surveiller et plan de jeu. Après : résumé, clés tactiques et joueurs décisifs.",
                        "Point d'attention (facultatif) : ex. « nos coups de pied arrêtés »", "Analyser le match"),
            "Competition" => ("Tendances de la compétition, équipes en forme, joueurs dominants et profils à cibler.",
                              "Point d'attention (facultatif) : ex. « les jeunes attaquants »", "Analyser la compétition"),
            "Recruit" => ("Décrivez le profil recherché : l'IA propose une short-list argumentée parmi les joueurs de la base.",
                          "Ex. « Latéral gauche de moins de 24 ans, rapide, bon centreur, qui défend bien en 1 contre 1 »", "Trouver des profils"),
            _ => ("Posez n'importe quelle question sur les joueurs, les matchs et les compétitions. L'assistant garde le fil de la conversation.",
                  string.Empty, "Envoyer")
        };
        UpdateEmptyState();
    }

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    // ------------------------------------------------------------------ Joueurs

    private void PlayerSearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        string[] terms = sender.Text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        sender.ItemsSource = terms.Length == 0
            ? null
            : _allPlayers.Where(p => terms.All(t => p.Search.Contains(t))).Take(12).ToList();
    }

    private void PlayerSearch_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is not AiPickItem item) return;
        AddPlayer(item);
        sender.Text = string.Empty;
        sender.ItemsSource = null;
    }

    private void AddPlayerById(Guid id)
    {
        if (_allPlayers.Count == 0) LoadReferenceData();
        if (_allPlayers.FirstOrDefault(p => p.Id == id) is { } item) AddPlayer(item);
    }

    private void AddPlayer(AiPickItem item)
    {
        if (_selectedPlayers.Any(p => p.Id == item.Id)) return;
        if (_mode == "Report") _selectedPlayers.Clear();
        if (_selectedPlayers.Count >= 4) return;
        _selectedPlayers.Add(item);
    }

    private void RemovePlayer_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is Guid id && _selectedPlayers.FirstOrDefault(p => p.Id == id) is { } item)
            _selectedPlayers.Remove(item);
    }

    // ------------------------------------------------------------------ Exécution

    private void Suggestion_Click(object sender, RoutedEventArgs e)
    {
        ChatBox.Text = (sender as Button)?.Content as string ?? string.Empty;
        RunButton_Click(sender, e);
    }

    private void ChatBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            RunButton_Click(sender, e);
        }
    }

    private void ClearChat_Click(object sender, RoutedEventArgs e)
    {
        _history.Clear();
        ConversationPanel.Children.Clear();
        UpdateEmptyState();
    }

    private async void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (_cts is not null) return; // une analyse à la fois
        ErrorBar.IsOpen = false;
        string focus = FocusBox.Text?.Trim() ?? string.Empty;
        _cts = new CancellationTokenSource();
        SetBusy(true);
        try
        {
            FootballAiResult result;
            switch (_mode)
            {
                case "Chat":
                    string question = ChatBox.Text?.Trim() ?? string.Empty;
                    if (question.Length == 0) return;
                    ChatBox.Text = string.Empty;
                    AddBubble(question, fromUser: true);
                    result = await App.FootballAi.AskAsync(question, _history.ToArray(), _cts.Token);
                    if (result.Success)
                    {
                        _history.Add(new AiChatMessage(AiMessageRole.User, question));
                        _history.Add(new AiChatMessage(AiMessageRole.Assistant, result.Answer!));
                        AddBubble(result.Answer!, fromUser: false);
                    }
                    break;
                case "Report":
                    if (_selectedPlayers.Count != 1) { ShowError("Choisissez un joueur."); return; }
                    ResultTitle.Text = "Rapport de scouting — " + _selectedPlayers[0].Label;
                    result = await App.FootballAi.ScoutingReportAsync(_selectedPlayers[0].Id, focus, _cts.Token);
                    break;
                case "Compare":
                    if (_selectedPlayers.Count < 2) { ShowError("Ajoutez au moins deux joueurs."); return; }
                    ResultTitle.Text = "Comparaison — " + string.Join(" / ", _selectedPlayers.Select(p => p.Label.Split(" · ")[0]));
                    result = await App.FootballAi.ComparePlayersAsync(_selectedPlayers.Select(p => p.Id).ToArray(), focus, _cts.Token);
                    break;
                case "Match":
                    if (MatchCombo.SelectedItem is not AiPickItem match) { ShowError("Choisissez un match."); return; }
                    ResultTitle.Text = match.Label;
                    result = await App.FootballAi.AnalyzeMatchAsync(match.Id, focus, _cts.Token);
                    break;
                case "Competition":
                    if (CompetitionCombo.SelectedIndex < 0 || CompetitionCombo.SelectedIndex >= _digests.Count) { ShowError("Aucune compétition avec des matchs terminés."); return; }
                    CompetitionDigest digest = _digests[CompetitionCombo.SelectedIndex];
                    ResultTitle.Text = $"{digest.Name} — saison {digest.Season}";
                    result = await App.FootballAi.AnalyzeCompetitionAsync(digest, focus, _cts.Token);
                    break;
                case "Recruit":
                    ResultTitle.Text = "Short-list de recrutement";
                    result = await App.FootballAi.RecruitmentAsync(focus, _cts.Token);
                    break;
                default:
                    return;
            }

            if (!result.Success)
            {
                ShowError(result.Error ?? "L'analyse a échoué.");
                return;
            }
            _lastAnswer = result.Answer ?? string.Empty;
            CopyButton.IsEnabled = true;
            if (_mode != "Chat")
            {
                SimpleMarkdown.Render(ResultText, _lastAnswer);
                ResultScroller.ChangeView(null, 0, null);
            }
            if (result.ModelId is { } model) ModelText.Text = AiModelCatalog.Describe(model);
        }
        catch (Exception ex)
        {
            ShowError("Erreur inattendue : " + ex.Message);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            SetBusy(false);
            UpdateEmptyState();
        }
    }

    private void AddBubble(string text, bool fromUser)
    {
        var block = new RichTextBlock { IsTextSelectionEnabled = true, FontSize = 14 };
        if (fromUser)
            block.Blocks.Add(new Microsoft.UI.Xaml.Documents.Paragraph { Inlines = { new Microsoft.UI.Xaml.Documents.Run { Text = text } } });
        else
            SimpleMarkdown.Render(block, text);

        var bubble = new Border
        {
            Child = block,
            Padding = new Thickness(14, 10, 14, 10),
            CornerRadius = new CornerRadius(12),
            MaxWidth = fromUser ? 640 : 900,
            HorizontalAlignment = fromUser ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Background = (Brush)Application.Current.Resources[fromUser ? "CM.DarkGreenBrush" : "CM.SurfaceBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CM.BorderBrush"],
            BorderThickness = new Thickness(fromUser ? 0 : 1)
        };
        ConversationPanel.Children.Add(bubble);
        ResultTitle.Text = "Conversation";
        DispatcherQueue.TryEnqueue(() => ResultScroller.ChangeView(null, ResultScroller.ScrollableHeight, null));
    }

    private void SetBusy(bool busy)
    {
        BusyRing.IsActive = busy;
        RunButton.IsEnabled = !busy;
        ChatSendButton.IsEnabled = !busy;
        if (busy && _mode != "Chat") ResultTitle.Text = "Analyse en cours…";
    }

    private void UpdateEmptyState() =>
        EmptyText.Visibility = Show(_mode == "Chat" ? ConversationPanel.Children.Count == 0 : ResultText.Blocks.Count == 0);

    private void ShowError(string message)
    {
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    private void UpdateModelText() =>
        ModelText.Text = AiModelCatalog.Describe(App.AiSettings.GetModelId() ?? AiModelCatalog.DefaultModelId);

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(_lastAnswer);
        Clipboard.SetContent(package);
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsPage));
}
