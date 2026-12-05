using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.AI;

public sealed class BackOfficeAdminAssistant : IAssistantService
{
    public Task<AssistantResponse> AskAsync(
        string prompt,
        AssistantContext context,
        CancellationToken cancellationToken = default)
    {
        bool isAdmin = context.RequesterRole is UserRole.DataModerator or UserRole.SystemAdmin;
        if (!isAdmin)
        {
            return Task.FromResult(new AssistantResponse(
                Summary: "Accès refusé : l'assistant gestion est réservé aux modérateurs de données et administrateurs.",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: true
            ));
        }

        return Task.FromResult(new AssistantResponse(
            Summary: $"[Proposition QA] Analyse de gestion pour : \"{prompt}\". Toute action sur les données ou tickets nécessite validation humaine.",
            Sources: new[] { "DataAuditTickets", "Players", "Users" },
            RequiresHumanApproval: true
        ));
    }

    public Task<IReadOnlyList<DataAuditTicket>> DetectDataAnomaliesAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<DataAuditTicket>>(Array.Empty<DataAuditTicket>());

    public Task<IReadOnlyList<DuplicateMergeProposal>> SuggestDuplicateMergesAsync(
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<DuplicateMergeProposal>>(Array.Empty<DuplicateMergeProposal>());

    public Task<AuditSummaryResult> AuditAccessLogsAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new AuditSummaryResult(
            FromDate: fromDate,
            ToDate: toDate,
            TotalEvents: 0,
            Summary: "Aucun événement d'audit chargé pour cette période."
        ));
}
