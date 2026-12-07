using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Tickets de contrôle qualité des données (rôles DataModerator et SystemAdmin, cf. NavigationCatalog).
/// </summary>
public sealed partial class AuditTicketsPage : Page
{
    private static readonly (string Key, string Label)[] Entities =
    {
        ("Player", "Joueur"), ("Match", "Match"), ("Club", "Club"), ("Competition", "Compétition")
    };

    private bool _initializing;

    public AuditTicketsPage()
    {
        InitializeComponent();
        _initializing = true;
        StatusFilter.Items.Add("Tous");
        foreach (TicketStatus status in Enum.GetValues<TicketStatus>())
            StatusFilter.Items.Add(Label(status));
        StatusFilter.SelectedIndex = 0;
        foreach (var entity in Entities)
            EntityPicker.Items.Add(entity.Label);
        EntityPicker.SelectedIndex = 0;
        _initializing = false;
        LoadTargets();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadTickets();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initializing)
            LoadTickets();
    }

    private void LoadTickets(Guid? keepSelection = null)
    {
        try
        {
            TicketStatus[] statuses = Enum.GetValues<TicketStatus>();
            IEnumerable<TicketStatus> wanted = StatusFilter.SelectedIndex > 0
                ? new[] { statuses[StatusFilter.SelectedIndex - 1] }
                : statuses;
            var items = wanted
                .SelectMany(s => App.AuditTickets.GetByStatus(s))
                .OrderByDescending(t => t.CreatedAt)
                .Select(ToItem)
                .ToArray();
            ListTitle.Text = $"TICKETS ({items.Length})";
            TicketList.ItemsSource = items;
            if (keepSelection is Guid id)
                TicketList.SelectedItem = items.FirstOrDefault(i => i.Id == id);
            UpdateButtons();
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger les tickets : {ex.Message}");
        }
    }

    private static TicketItem ToItem(DataAuditTicket ticket)
    {
        string entity = Entities.FirstOrDefault(e => e.Key == ticket.TargetEntity).Label ?? ticket.TargetEntity;
        string target = TargetName(ticket.TargetEntity, ticket.TargetId);
        if (!string.IsNullOrEmpty(target))
            entity = $"{entity} « {target} »";
        string assignee = ticket.AssignedAdminId is Guid adminId
            ? App.Users.FindById(adminId)?.FullName ?? "inconnu"
            : "non assigné";
        return new TicketItem(
            ticket.Id,
            $"{Label(ticket.Status)} · {entity}",
            ticket.AnomalyDescription,
            $"Créé le {ticket.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm} · {assignee}");
    }

    private void OnEntityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_initializing)
            LoadTargets();
    }

    /// <summary>Éléments réels pouvant faire l'objet d'un signalement, selon le type choisi.</summary>
    private void LoadTargets()
    {
        try
        {
            string key = Entities[Math.Max(0, EntityPicker.SelectedIndex)].Key;
            TargetItem[] targets = key switch
            {
                "Player" => App.Players.GetAll().OrderBy(p => p.FullName).Select(p => new TargetItem(p.Id, p.FullName)).ToArray(),
                "Club" => App.Clubs.GetAll().OrderBy(c => c.Name).Select(c => new TargetItem(c.Id, c.Name)).ToArray(),
                "Competition" => App.Competitions.GetAll().Select(c => new TargetItem(c.Id, c.Name)).ToArray(),
                "Match" => App.MatchService.Search(new MatchSearchCriteria())
                    .Select(m => new TargetItem(m.Match.Id, $"{m.DateLabel} · {m.HomeName} – {m.AwayName}")).ToArray(),
                _ => Array.Empty<TargetItem>()
            };
            TargetPicker.ItemsSource = targets;
            TargetPicker.SelectedIndex = targets.Length > 0 ? 0 : -1;
        }
        catch (Exception ex)
        {
            TargetPicker.ItemsSource = Array.Empty<TargetItem>();
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger les éléments : {ex.Message}");
        }
    }

    private static string TargetName(string entity, Guid id)
    {
        try
        {
            return entity switch
            {
                "Player" => App.Players.GetById(id)?.FullName ?? string.Empty,
                "Club" => App.Clubs.GetAll().FirstOrDefault(c => c.Id == id)?.Name ?? string.Empty,
                "Competition" => App.Competitions.GetAll().FirstOrDefault(c => c.Id == id)?.Name ?? string.Empty,
                _ => string.Empty
            };
        }
        catch
        {
            return string.Empty;
        }
    }

    private void OnTicketSelected(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons()
    {
        DataAuditTicket? ticket = SelectedTicket();
        bool closed = ticket is null || ticket.Status is TicketStatus.Resolved or TicketStatus.Dismissed;
        TakeButton.IsEnabled = !closed && ticket!.Status == TicketStatus.Open;
        ResolveButton.IsEnabled = !closed;
        DismissButton.IsEnabled = !closed;
    }

    private DataAuditTicket? SelectedTicket() =>
        TicketList.SelectedItem is TicketItem item ? App.AuditTickets.GetById(item.Id) : null;

    private void OnTakeClick(object sender, RoutedEventArgs e) => ChangeStatus(TicketStatus.InReview, assignToMe: true);
    private void OnResolveClick(object sender, RoutedEventArgs e) => ChangeStatus(TicketStatus.Resolved, assignToMe: false);
    private void OnDismissClick(object sender, RoutedEventArgs e) => ChangeStatus(TicketStatus.Dismissed, assignToMe: false);

    private void ChangeStatus(TicketStatus status, bool assignToMe)
    {
        DataAuditTicket? ticket = SelectedTicket();
        UserDto? user = App.SessionService.CurrentUser;
        if (ticket is null || user is null)
            return;
        try
        {
            ticket.Status = status;
            if (assignToMe || ticket.AssignedAdminId is null)
                ticket.AssignedAdminId = user.Id;
            App.AuditTickets.Update(ticket);
            ShowMessage(InfoBarSeverity.Success, $"Ticket passé à « {Label(status)} ».");
            LoadTickets(ticket.Id);
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Mise à jour impossible : {ex.Message}");
        }
    }

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        if (TargetPicker.SelectedItem is not TargetItem target)
        {
            ShowMessage(InfoBarSeverity.Warning, "Choisissez l'élément concerné.");
            return;
        }
        string description = DescriptionBox.Text.Trim();
        if (description.Length < 10)
        {
            ShowMessage(InfoBarSeverity.Warning, "Décrivez l'anomalie en au moins 10 caractères.");
            return;
        }
        try
        {
            App.AuditTickets.Add(new DataAuditTicket
            {
                TargetEntity = Entities[Math.Max(0, EntityPicker.SelectedIndex)].Key,
                TargetId = target.Id,
                AnomalyDescription = description
            });
            DescriptionBox.Text = string.Empty;
            ShowMessage(InfoBarSeverity.Success, "Ticket créé.");
            LoadTickets();
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Création impossible : {ex.Message}");
        }
    }

    private static string Label(TicketStatus status) => status switch
    {
        TicketStatus.Open => "Ouvert",
        TicketStatus.InReview => "En cours",
        TicketStatus.Resolved => "Résolu",
        TicketStatus.Dismissed => "Rejeté",
        _ => status.ToString()
    };

    private void ShowMessage(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }

    public sealed record TargetItem(Guid Id, string Label);

    public sealed record TicketItem(Guid Id, string Header, string Description, string Meta);
}
