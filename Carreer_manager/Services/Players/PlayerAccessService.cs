using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Players;

/// <summary>
/// Autorise la lecture d'un profil Player courant ou des joueurs de clubs explicitement affectés au Manager.
/// Les autres rôles restent refusés jusqu'à une politique métier distincte et vérifiée.
/// </summary>
public sealed class PlayerAccessService
{
    private const int MaximumSearchPage = 50;
    private readonly ISessionService _sessions;
    private readonly UserRepository _users;
    private readonly IPlayerRepository _players;

    public PlayerAccessService(ISessionService sessions, UserRepository users, IPlayerRepository players)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _players = players ?? throw new ArgumentNullException(nameof(players));
    }

    public bool HasReadableScope
    {
        get
        {
            User? actor = GetCurrentActor();
            if (actor is null) return false;
            return actor.Role switch
            {
                UserRole.Admin or UserRole.SystemAdmin => true,
                UserRole.Manager => GetClubIds(actor.Id).Count > 0,
                UserRole.Player => actor.LinkedPlayerId is Guid playerId && _players.GetById(playerId) is not null,
                _ => false
            };
        }
    }

    public IReadOnlyList<Player> SearchAccessiblePlayers(
        string? name = null,
        Carreer_manager.Enums.ValidationStatus? status = null,
        string? primaryPosition = null,
        int limit = MaximumSearchPage)
    {
        if (limit is < 1 or > MaximumSearchPage)
            throw new ArgumentOutOfRangeException(nameof(limit), "La limite de joueurs doit être entre 1 et 50.");
        User actor = RequireCurrentActor();

        if (actor.Role == UserRole.Player)
        {
            if (actor.LinkedPlayerId is not Guid linkedId || _players.GetById(linkedId) is not Player player)
                return Array.Empty<Player>();
            return MatchesFilters(player, name, status, primaryPosition) ? new[] { player } : Array.Empty<Player>();
        }

        if (IsAdmin(actor))
            return _players.SearchBounded(name, null, status, limit, primaryPosition);

        if (actor.Role != UserRole.Manager)
            throw new UnauthorizedAccessException("Ce rôle n'a pas accès à la consultation des joueurs.");

        var accessible = GetClubIds(actor.Id)
            .SelectMany(clubId => _players.SearchBounded(name, clubId, status, limit, primaryPosition))
            .GroupBy(player => player.Id)
            .Select(group => group.First())
            .OrderBy(player => player.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(player => player.Id)
            .Take(limit)
            .ToArray();
        return accessible;
    }

    public Player GetAccessiblePlayer(Guid playerId)
    {
        if (playerId == Guid.Empty) throw new ArgumentException("Identifiant de joueur vide.", nameof(playerId));
        User actor = RequireCurrentActor();
        Player player = _players.GetById(playerId) ?? throw new KeyNotFoundException("Joueur introuvable.");
        if (CanView(actor, player)) return player;
        throw new UnauthorizedAccessException("Le joueur demandé n'est pas dans le périmètre autorisé.");
    }

    public Player RequireManageAccess(Guid playerId)
    {
        if (playerId == Guid.Empty) throw new ArgumentException("Identifiant de joueur vide.", nameof(playerId));
        User actor = RequireCurrentActor();
        if (IsAdmin(actor))
            return _players.GetById(playerId) ?? throw new KeyNotFoundException("Joueur introuvable.");
        if (actor.Role != UserRole.Manager)
            throw new UnauthorizedAccessException("Seul un Manager affecté au club peut modifier les références médias.");
        Player player = _players.GetById(playerId) ?? throw new KeyNotFoundException("Joueur introuvable.");
        if (player.ClubId is Guid clubId && GetClubIds(actor.Id).Contains(clubId)) return player;
        throw new UnauthorizedAccessException("Le joueur n'appartient à aucun club explicitement affecté à ce Manager.");
    }

    public bool CanManagePlayer(Guid playerId)
    {
        try
        {
            _ = RequireManageAccess(playerId);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Administrateurs : accès complet à tous les joueurs.</summary>
    private static bool IsAdmin(User actor) => actor.Role is UserRole.Admin or UserRole.SystemAdmin;

    private bool CanView(User actor, Player player) => actor.Role switch
    {
        UserRole.Admin or UserRole.SystemAdmin => true,
        UserRole.Player => actor.LinkedPlayerId == player.Id,
        UserRole.Manager => player.ClubId is Guid clubId && GetClubIds(actor.Id).Contains(clubId),
        _ => false
    };

    private IReadOnlyList<Guid> GetClubIds(Guid userId) =>
        _users.GetUserClubIds(userId);

    private User RequireCurrentActor() => GetCurrentActor()
        ?? throw new UnauthorizedAccessException("Une session M3 active est nécessaire.");

    private User? GetCurrentActor()
    {
        bool isValid = Task.Run(async () => await _sessions.ValidateCurrentSessionAsync()).GetAwaiter().GetResult();
        if (!isValid) return null;
        var identity = _sessions.CurrentUser;
        if (identity is null || !identity.IsActive || !Enum.IsDefined(typeof(UserRole), identity.Role)) return null;

        User? persisted = _users.FindById(identity.Id);
        if (persisted is null || persisted.Status != AccountStatus.Active
            || persisted.CanonicalRole != identity.Role || persisted.Role != identity.Role)
            return null;
        return persisted;
    }

    private static bool MatchesFilters(
        Player player,
        string? name,
        Carreer_manager.Enums.ValidationStatus? status,
        string? primaryPosition) =>
        (string.IsNullOrWhiteSpace(name) || player.FullName.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase))
        && (!status.HasValue || player.Status == status.Value)
        && (string.IsNullOrWhiteSpace(primaryPosition)
            || player.PrimaryPosition.Equals(primaryPosition.Trim(), StringComparison.OrdinalIgnoreCase));
}
