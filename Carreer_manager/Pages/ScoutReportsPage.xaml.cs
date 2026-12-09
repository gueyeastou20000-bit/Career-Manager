using System.Globalization;
using System.Text.RegularExpressions;
using Carreer_manager.Components;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Scouting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed record DossierItem(ScoutDossier Dossier, string Header, string SubHeader, string Badge) { public override string ToString() => $"{Header}, {SubHeader}, {Badge}"; }
public sealed record EngagementItem(ScoutEngagement Engagement, string Header, string Mission, string Terms) { public override string ToString() => $"{Header}. {Mission}"; }
public sealed record ScoutChoice(Guid Id, string Label, bool Available) { public override string ToString() => Label; }
public sealed record EngagementChoice(Guid Id, string Label) { public override string ToString() => Label; }

/// <summary>
/// Relation Manager-Scout : le Manager engage des scouts et lit leurs dossiers ;
/// le Scout répond aux propositions et rédige des dossiers joueurs.
/// </summary>
public sealed partial class ScoutReportsPage : Page
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private ScoutDossier? _editing;
    private ScoutDossier? _selectedReceived;
    private bool _loading;
    private CancellationTokenSource? _searchDelay;

    private bool _isAdmin;

    public ScoutReportsPage()
    {
        InitializeComponent();
        VerdictPicker.ItemsSource = Enum.GetValues<ScoutVerdict>().Select(v => v.Label()).ToArray();
        VerdictPicker.SelectedIndex = (int)ScoutVerdict.Follow;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var actor = App.ScoutingWorkflow.CurrentActor();
        if (actor?.Role == UserRole.Manager)
        {
            SpaceText.Text = "ESPACE MANAGER";
            PageSubtitle.Text = "Consultez les dossiers envoyés par vos scouts et gérez vos accords (contrats négociés sur WhatsApp).";
            ManagerPivot.Visibility = Visibility.Visible;
            LoadManager();
        }
        else if (actor?.Role == UserRole.Scout)
        {
            SpaceText.Text = "ESPACE SCOUT";
            PageSubtitle.Text = "Répondez aux propositions des managers, puis rédigez vos dossiers joueurs : stats, analyse vidéo, jugement et avis.";
            ScoutPivot.Visibility = Visibility.Visible;
            LoadScout();
        }
        else if (actor?.Role is UserRole.Admin or UserRole.SystemAdmin)
        {
            _isAdmin = true;
            SpaceText.Text = "SUPERVISION ADMINISTRATEUR";
            PageSubtitle.Text = "Vue d'ensemble de tous les dossiers de scouting et de tous les accords managers / scouts.";
            ReceivedTab.Header = "Tous les dossiers";
            AgreementsTab.Header = "Tous les accords";
            ProposeButton.IsEnabled = false;
            ManagerPivot.Visibility = Visibility.Visible;
            LoadManager();
        }
        else
        {
            PageSubtitle.Text = "Les rapports de scouts sont réservés aux managers et aux scouts.";
        }
    }

    // ======================= MANAGER =======================

    private void LoadManager()
    {
        try
        {
            var dossiers = App.ScoutingWorkflow.GetMyDossiers();
            ReceivedTitle.Text = $"DOSSIERS REÇUS ({dossiers.Count})";
            ReceivedList.ItemsSource = dossiers.Select(ToItem).ToArray();
            if (dossiers.Count == 0) ShowDetail(null);
            else ReceivedList.SelectedIndex = 0;

            LoadEngagements(ManagerEngagementList);
            if (_isAdmin) return; // l'administrateur consulte, il n'engage pas de scout
            ScoutPicker.ItemsSource = App.ScoutingWorkflow.GetScoutDirectory()
                .Select(s => new ScoutChoice(s.Id, s.HasOpenEngagement ? $"{s.FullName} — accord en cours" : $"{s.FullName} ({s.Email})", !s.HasOpenEngagement))
                .ToArray();
        }
        catch (Exception ex)
        {
            Show(InfoBarSeverity.Error, ex.Message);
        }
    }

    private void OnReceivedSelected(object sender, SelectionChangedEventArgs e) =>
        ShowDetail((ReceivedList.SelectedItem as DossierItem)?.Dossier);

    private void ShowDetail(ScoutDossier? dossier)
    {
        _selectedReceived = dossier;
        FeedbackButton.IsEnabled = dossier is not null && !_isAdmin;
        if (dossier is null)
        {
            DetailTitle.Text = "Aucun dossier sélectionné";
            DetailMeta.Text = "Les dossiers apparaissent ici dès qu'un scout sous accord vous les envoie.";
            DetailVerdict.Text = DetailRatings.Text = DetailStats.Text = DetailVideo.Text =
                DetailStrengths.Text = DetailWeaknesses.Text = DetailSummary.Text = FeedbackBox.Text = string.Empty;
            DetailVideoList.ItemsSource = null;
            return;
        }

        DetailTitle.Text = string.IsNullOrWhiteSpace(dossier.Title) ? dossier.PlayerName : $"{dossier.PlayerName} — {dossier.Title}";
        DetailMeta.Text = $"{dossier.PlayerClub} · par {dossier.AuthorName} · envoyé le {(dossier.SentAt ?? dossier.CreatedAt).ToLocalTime().ToString("d MMMM yyyy", Fr)}";
        DetailVerdict.Text = $"Recommandation : {dossier.Verdict.Label()}";
        DetailRatings.Text = $"Technique {dossier.TechnicalRating}/10 · Tactique {dossier.TacticalRating}/10 · Physique {dossier.PhysicalRating}/10 · Mental {dossier.MentalRating}/10 · Moyenne {dossier.AverageRating.ToString("0.0", Fr)}";
        DetailStats.Text = OrDash(dossier.StatsSnapshot);
        DetailVideo.Text = OrDash(dossier.VideoAnalysis);
        DetailStrengths.Text = OrDash(dossier.Strengths);
        DetailWeaknesses.Text = OrDash(dossier.Weaknesses);
        DetailSummary.Text = OrDash(dossier.Summary);
        FeedbackBox.Text = dossier.ManagerFeedback;
        try { DetailVideoList.ItemsSource = App.PlayerContent.GetVerifiedVideosForPlayer(dossier.PlayerId); }
        catch { DetailVideoList.ItemsSource = null; }
    }

    private void OnFeedbackClick(object sender, RoutedEventArgs e)
    {
        if (_selectedReceived is null) return;
        try
        {
            App.ScoutingWorkflow.SetManagerFeedback(_selectedReceived.Id, FeedbackBox.Text);
            _selectedReceived.ManagerFeedback = FeedbackBox.Text.Trim();
            Show(InfoBarSeverity.Success, "Retour enregistré ; le scout le verra dans son dossier.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnManagerEngagementSelected(object sender, SelectionChangedEventArgs e)
    {
        var engagement = (ManagerEngagementList.SelectedItem as EngagementItem)?.Engagement;
        EndEngagementButton.IsEnabled = engagement?.Status is EngagementStatus.Proposed or EngagementStatus.Accepted;
        ManagerWhatsAppButton.IsEnabled = !string.IsNullOrWhiteSpace(engagement?.WhatsAppContact);
    }

    private void OnProposeClick(object sender, RoutedEventArgs e)
    {
        if (ScoutPicker.SelectedItem is not ScoutChoice scout)
        {
            Show(InfoBarSeverity.Warning, "Choisissez un scout.");
            return;
        }
        if (!scout.Available)
        {
            Show(InfoBarSeverity.Warning, "Une proposition ou un accord est déjà en cours avec ce scout.");
            return;
        }
        try
        {
            App.ScoutingWorkflow.ProposeEngagement(scout.Id, MissionBox.Text, TermsBox.Text, WhatsAppBox.Text);
            MissionBox.Text = TermsBox.Text = WhatsAppBox.Text = string.Empty;
            LoadManager();
            Show(InfoBarSeverity.Success, "Proposition envoyée. Le scout peut l'accepter depuis son espace.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private async void OnEndEngagementClick(object sender, RoutedEventArgs e)
    {
        if ((ManagerEngagementList.SelectedItem as EngagementItem)?.Engagement is not ScoutEngagement engagement) return;
        if (!await Services.UiDialogs.ConfirmAsync(XamlRoot, "Mettre fin à l'accord ?",
                $"{engagement.ScoutName} ne pourra plus vous envoyer de nouveaux dossiers.", "Mettre fin", destructive: true))
            return;
        try
        {
            App.ScoutingWorkflow.EndEngagement(engagement.Id);
            LoadManager();
            Show(InfoBarSeverity.Success, "Accord clos.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    // ======================= SCOUT =======================

    private void LoadScout()
    {
        try
        {
            LoadEngagements(ScoutEngagementList);
            var active = App.ScoutingWorkflow.GetMyEngagements().Where(x => x.Status == EngagementStatus.Accepted).ToArray();
            EngagementPicker.ItemsSource = active.Select(x => new EngagementChoice(x.Id, $"{x.ManagerName} — {Shorten(x.Mission, 60)}")).ToArray();
            if (active.Length > 0 && EngagementPicker.SelectedIndex < 0) EngagementPicker.SelectedIndex = 0;

            var dossiers = App.ScoutingWorkflow.GetMyDossiers();
            MyDossierList.ItemsSource = dossiers.Select(ToItem).ToArray();

            bool canWrite = active.Length > 0;
            EditorPanel.Opacity = canWrite ? 1 : 0.5;
            EditorPanel.IsHitTestVisible = canWrite;
            if (canWrite)
            {
                SearchPlayers(PlayerSearchBox.Text);
            }
            else
            {
                Show(InfoBarSeverity.Informational, "Acceptez d'abord une proposition d'un manager : vous pourrez ensuite rédiger des dossiers joueurs.");
                ScoutPivot.SelectedItem = OffersTab;
            }
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnScoutEngagementSelected(object sender, SelectionChangedEventArgs e)
    {
        var engagement = (ScoutEngagementList.SelectedItem as EngagementItem)?.Engagement;
        bool pending = engagement?.Status == EngagementStatus.Proposed;
        AcceptButton.IsEnabled = DeclineButton.IsEnabled = pending;
        ScoutWhatsAppButton.IsEnabled = !string.IsNullOrWhiteSpace(engagement?.WhatsAppContact);
    }

    private void OnAcceptClick(object sender, RoutedEventArgs e) => Respond(true);
    private void OnDeclineClick(object sender, RoutedEventArgs e) => Respond(false);

    private void Respond(bool accept)
    {
        if ((ScoutEngagementList.SelectedItem as EngagementItem)?.Engagement is not ScoutEngagement engagement) return;
        try
        {
            App.ScoutingWorkflow.RespondToEngagement(engagement.Id, accept);
            LoadScout();
            Show(InfoBarSeverity.Success, accept
                ? $"Accord accepté avec {engagement.ManagerName}. Vous pouvez rédiger vos dossiers dans « Mes dossiers joueurs »."
                : "Proposition refusée.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnPlayerSearchChanged(object sender, TextChangedEventArgs e)
    {
        _searchDelay?.Cancel();
        _searchDelay = new CancellationTokenSource();
        var token = _searchDelay.Token;
        _ = Task.Delay(300, token).ContinueWith(t =>
        {
            if (!t.IsCanceled) DispatcherQueue.TryEnqueue(() => SearchPlayers(PlayerSearchBox.Text));
        }, TaskScheduler.Default);
    }

    private void SearchPlayers(string? text, Guid? keepId = null)
    {
        try
        {
            Guid? selected = keepId ?? (DossierPlayerPicker.SelectedItem as ScoutablePlayer)?.Id;
            var players = App.ScoutingWorkflow.SearchScoutablePlayers(text).ToList();
            if (selected is Guid id && players.All(p => p.Id != id) && _editing?.PlayerId == id)
                players.Insert(0, new ScoutablePlayer(id, _editing.PlayerName, _editing.PlayerClub, string.Empty, PlayerLevel.Professional, Enums.ValidationStatus.Verified));
            _loading = true;
            DossierPlayerPicker.ItemsSource = players;
            DossierPlayerPicker.SelectedItem = players.FirstOrDefault(p => p.Id == selected);
        }
        catch (UnauthorizedAccessException) { DossierPlayerPicker.ItemsSource = null; }
        finally { _loading = false; }
    }

    private void OnDossierPlayerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        LoadEditorVideos((DossierPlayerPicker.SelectedItem as ScoutablePlayer)?.Id);
    }

    private void LoadEditorVideos(Guid? playerId)
    {
        IReadOnlyList<PlayerVideo> videos = Array.Empty<PlayerVideo>();
        if (playerId is Guid id)
        {
            try { videos = App.PlayerContent.GetVerifiedVideosForPlayer(id); } catch { }
        }
        EditorVideoList.ItemsSource = videos;
        NoVideoText.Visibility = videos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnFetchStatsClick(object sender, RoutedEventArgs e)
    {
        if (DossierPlayerPicker.SelectedItem is not ScoutablePlayer player)
        {
            Show(InfoBarSeverity.Warning, "Choisissez d'abord le joueur observé.");
            return;
        }
        try
        {
            StatsBox.Text = App.ScoutingWorkflow.BuildStatsSnapshot(player.Id);
            Show(InfoBarSeverity.Success, "Statistiques importées ; vous pouvez les compléter.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private async void OnImproveClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        TextBox box = target == nameof(SummaryBox) ? SummaryBox : VideoAnalysisBox;
        string section = target == nameof(SummaryBox) ? "Jugement et avis général" : "Analyse vidéo";
        SetBusy(true);
        try
        {
            var result = await App.ScoutWriting.ImproveAsync(section, box.Text);
            if (!result.Success)
            {
                Show(InfoBarSeverity.Warning, result.Message);
                return;
            }
            if (await VideoPlayback.ConfirmAiProposalAsync(XamlRoot, result.Text))
            {
                box.Text = result.Text;
                Show(InfoBarSeverity.Success, "Texte remplacé par la proposition de l'IA. Pensez à enregistrer.");
            }
        }
        finally { SetBusy(false); }
    }

    private void OnNewDossierClick(object sender, RoutedEventArgs e)
    {
        MyDossierList.SelectedItem = null;
        FillEditor(null);
    }

    private void OnMyDossierSelected(object sender, SelectionChangedEventArgs e)
    {
        if (MyDossierList.SelectedItem is DossierItem item) FillEditor(item.Dossier);
    }

    private void FillEditor(ScoutDossier? dossier)
    {
        _editing = dossier;
        bool editable = dossier is null || dossier.Status == ScoutReportStatus.Draft;
        EditorTitle.Text = dossier is null ? "NOUVEAU DOSSIER JOUEUR"
            : editable ? "BROUILLON" : $"ENVOYÉ LE {(dossier.SentAt ?? dossier.CreatedAt).ToLocalTime().ToString("d MMM yyyy", Fr).ToUpperInvariant()} — LECTURE SEULE";
        if (dossier is not null && !string.IsNullOrWhiteSpace(dossier.ManagerFeedback))
            Show(InfoBarSeverity.Informational, $"Retour du manager : {dossier.ManagerFeedback}");

        if (dossier?.EngagementId is Guid engagementId && EngagementPicker.ItemsSource is IEnumerable<EngagementChoice> choices)
            EngagementPicker.SelectedItem = choices.FirstOrDefault(c => c.Id == engagementId) ?? EngagementPicker.SelectedItem;

        PlayerSearchBox.Text = string.Empty;
        SearchPlayers(null, dossier?.PlayerId);
        if (dossier is null) DossierPlayerPicker.SelectedItem = null;
        LoadEditorVideos(dossier?.PlayerId);

        DossierTitleBox.Text = dossier?.Title ?? string.Empty;
        TechnicalBox.Value = dossier?.TechnicalRating ?? 5;
        TacticalBox.Value = dossier?.TacticalRating ?? 5;
        PhysicalBox.Value = dossier?.PhysicalRating ?? 5;
        MentalBox.Value = dossier?.MentalRating ?? 5;
        StatsBox.Text = dossier?.StatsSnapshot ?? string.Empty;
        VideoAnalysisBox.Text = dossier?.VideoAnalysis ?? string.Empty;
        StrengthsBox.Text = dossier?.Strengths ?? string.Empty;
        WeaknessesBox.Text = dossier?.Weaknesses ?? string.Empty;
        SummaryBox.Text = dossier?.Summary ?? string.Empty;
        VerdictPicker.SelectedIndex = (int)(dossier?.Verdict ?? ScoutVerdict.Follow);

        foreach (Control control in new Control[] { EngagementPicker, PlayerSearchBox, DossierPlayerPicker, DossierTitleBox, TechnicalBox, TacticalBox,
                     PhysicalBox, MentalBox, StatsBox, VideoAnalysisBox, StrengthsBox, WeaknessesBox, SummaryBox, VerdictPicker,
                     FetchStatsButton, ImproveVideoButton, ImproveSummaryButton, SaveDraftButton, SendButton })
            control.IsEnabled = editable;
    }

    private ScoutDossier? CollectEditor()
    {
        if (EngagementPicker.SelectedItem is not EngagementChoice engagement)
        {
            Show(InfoBarSeverity.Warning, "Choisissez le manager destinataire (accord actif).");
            return null;
        }
        if (DossierPlayerPicker.SelectedItem is not ScoutablePlayer player)
        {
            Show(InfoBarSeverity.Warning, "Choisissez le joueur observé.");
            return null;
        }
        var dossier = _editing ?? new ScoutDossier();
        dossier.EngagementId = engagement.Id;
        dossier.PlayerId = player.Id;
        dossier.PlayerName = player.FullName;
        dossier.Title = DossierTitleBox.Text;
        dossier.TechnicalRating = Rating(TechnicalBox);
        dossier.TacticalRating = Rating(TacticalBox);
        dossier.PhysicalRating = Rating(PhysicalBox);
        dossier.MentalRating = Rating(MentalBox);
        dossier.StatsSnapshot = StatsBox.Text;
        dossier.VideoAnalysis = VideoAnalysisBox.Text;
        dossier.Strengths = StrengthsBox.Text;
        dossier.Weaknesses = WeaknessesBox.Text;
        dossier.Summary = SummaryBox.Text;
        dossier.Verdict = (ScoutVerdict)Math.Max(0, VerdictPicker.SelectedIndex);
        return dossier;
    }

    private bool SaveEditor()
    {
        var dossier = CollectEditor();
        if (dossier is null) return false;
        try
        {
            _editing = App.ScoutingWorkflow.SaveDraft(dossier);
            return true;
        }
        catch (Exception ex)
        {
            Show(InfoBarSeverity.Error, ex.Message);
            return false;
        }
    }

    private void OnSaveDraftClick(object sender, RoutedEventArgs e)
    {
        if (!SaveEditor()) return;
        Guid id = _editing!.Id;
        LoadScout();
        SelectMyDossier(id);
        Show(InfoBarSeverity.Success, "Brouillon enregistré.");
    }

    private async void OnSendClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SummaryBox.Text))
        {
            Show(InfoBarSeverity.Warning, "Rédigez votre jugement et avis général avant l'envoi.");
            return;
        }
        if (!SaveEditor()) return;
        string manager = (EngagementPicker.SelectedItem as EngagementChoice)?.Label.Split(" — ")[0] ?? "le manager";
        if (!await Services.UiDialogs.ConfirmAsync(XamlRoot, "Envoyer le dossier ?",
                $"Le dossier sera transmis à {manager} et ne pourra plus être modifié.", "Envoyer"))
            return;
        try
        {
            Guid id = _editing!.Id;
            App.ScoutingWorkflow.SendDossier(id);
            LoadScout();
            SelectMyDossier(id);
            Show(InfoBarSeverity.Success, $"Dossier envoyé à {manager}.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void SelectMyDossier(Guid id)
    {
        if (MyDossierList.ItemsSource is IEnumerable<DossierItem> items)
            MyDossierList.SelectedItem = items.FirstOrDefault(i => i.Dossier.Id == id);
    }

    // ======================= COMMUN =======================

    private void LoadEngagements(ListView list)
    {
        var items = App.ScoutingWorkflow.GetMyEngagements().Select(x =>
        {
            bool manager = list == ManagerEngagementList;
            string who = manager ? x.ScoutName : x.ManagerName;
            string header = $"{who} — {x.Status.Label()} · {x.CreatedAt.ToLocalTime().ToString("d MMM yyyy", Fr)}";
            string terms = string.IsNullOrWhiteSpace(x.ContractTerms) ? "Contrat : à négocier sur WhatsApp" : $"Contrat : {x.ContractTerms}";
            if (!string.IsNullOrWhiteSpace(x.WhatsAppContact)) terms += $" · WhatsApp {x.WhatsAppContact}";
            return new EngagementItem(x, header, $"Mission : {x.Mission}", terms);
        }).ToArray();
        list.ItemsSource = items;
    }

    private async void OnWhatsAppClick(object sender, RoutedEventArgs e)
    {
        var list = sender == ManagerWhatsAppButton ? ManagerEngagementList : ScoutEngagementList;
        string? contact = (list.SelectedItem as EngagementItem)?.Engagement.WhatsAppContact;
        string digits = Regex.Replace(contact ?? string.Empty, "[^0-9]", string.Empty);
        if (digits.Length < 6)
        {
            Show(InfoBarSeverity.Warning, "Aucun numéro WhatsApp valide pour cet accord.");
            return;
        }
        await Windows.System.Launcher.LaunchUriAsync(new Uri($"https://wa.me/{digits}"));
    }

    private async void OnOpenVideoClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PlayerVideo video }) return;
        string? error = await VideoPlayback.OpenAsync(video, XamlRoot);
        if (error is not null) Show(InfoBarSeverity.Warning, error);
    }

    private static DossierItem ToItem(ScoutDossier d)
    {
        string header = string.IsNullOrWhiteSpace(d.Title) ? d.PlayerName : $"{d.PlayerName} — {d.Title}";
        string sub = $"{d.PlayerClub} · par {d.AuthorName} · moyenne {d.AverageRating.ToString("0.0", Fr)}/10";
        string badge = $"{d.Verdict.Label()} · {d.Status.Label()}" + (string.IsNullOrWhiteSpace(d.ManagerFeedback) ? string.Empty : " · retour reçu");
        return new DossierItem(d, header, sub, badge);
    }

    private void SetBusy(bool busy)
    {
        AiProgress.IsActive = busy;
        AiProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ImproveVideoButton.IsEnabled = ImproveSummaryButton.IsEnabled = !busy && (_editing is null || _editing.Status == ScoutReportStatus.Draft);
    }

    private static int Rating(NumberBox box) => double.IsNaN(box.Value) ? 5 : (int)Math.Clamp(Math.Round(box.Value), 1, 10);
    private static string OrDash(string text) => string.IsNullOrWhiteSpace(text) ? "—" : text;
    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..max] + "…";

    private void Show(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }
}
