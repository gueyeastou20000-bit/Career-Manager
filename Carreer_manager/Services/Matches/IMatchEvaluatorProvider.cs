using Carreer_manager.Enums;

namespace Carreer_manager.Services.Matches;

/// <summary>Utilisateur authentifié qui réalise une évaluation.</summary>
public sealed record MatchEvaluator(Guid UserId, UserRole Role, string DisplayName);

/// <summary>
/// Point d'intégration avec le module d'authentification (hors périmètre du module matchs).
/// L'auteur d'une évaluation est toujours fourni par ce contrat, jamais par l'interface :
/// un rôle choisi librement dans l'écran n'est pas une preuve d'identité.
/// </summary>
public interface IMatchEvaluatorProvider
{
    /// <summary>Évaluateur courant, ou null si aucun utilisateur authentifié n'est disponible.</summary>
    MatchEvaluator? GetCurrentEvaluator();
}

/// <summary>
/// Implémentation par défaut tant que l'authentification n'est pas intégrée :
/// aucune identité, donc aucune évaluation ne peut être créée (consultation possible).
/// </summary>
public sealed class UnavailableMatchEvaluatorProvider : IMatchEvaluatorProvider
{
    public MatchEvaluator? GetCurrentEvaluator() => null;
}

/// <summary>
/// Évaluateur issu de la session authentifiée : l'identité et le rôle viennent toujours
/// du compte connecté (jamais d'un choix fait dans l'écran). Compte inactif ⇒ aucune évaluation.
/// </summary>
public sealed class SessionMatchEvaluatorProvider : IMatchEvaluatorProvider
{
    private readonly Carreer_manager.Contracts.ISessionService _sessions;

    public SessionMatchEvaluatorProvider(Carreer_manager.Contracts.ISessionService sessions)
        => _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));

    public MatchEvaluator? GetCurrentEvaluator()
    {
        if (!_sessions.IsAuthenticated || _sessions.CurrentUser is not { IsActive: true } user)
            return null;
        UserRole? role = user.Role switch
        {
            Carreer_manager.Domain.Enums.UserRole.Scout => UserRole.Scout,
            Carreer_manager.Domain.Enums.UserRole.VideoAnalyst => UserRole.VideoAnalyst,
            Carreer_manager.Domain.Enums.UserRole.Manager => UserRole.Manager,
            Carreer_manager.Domain.Enums.UserRole.Player => UserRole.Player,
            Carreer_manager.Domain.Enums.UserRole.Analyst => UserRole.Analyst,
            Carreer_manager.Domain.Enums.UserRole.DataModerator => UserRole.DataModerator,
            Carreer_manager.Domain.Enums.UserRole.Admin => UserRole.Admin,
            Carreer_manager.Domain.Enums.UserRole.SystemAdmin => UserRole.SystemAdmin,
            _ => null
        };
        return role is null ? null : new MatchEvaluator(user.Id, role.Value, user.FullName);
    }
}
