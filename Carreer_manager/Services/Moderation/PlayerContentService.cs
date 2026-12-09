using UserRole = Carreer_manager.Domain.Enums.UserRole;
using System.Globalization;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Moderation;

public sealed record PendingPlayerProfile(Guid PlayerId, string FullName, string Club, string Position, PlayerLevel Level,
    DateOnly BirthDate, string AccountEmail, Guid? AccountId, AccountStatus? AccountStatus, DateTimeOffset? CreatedAt);

public sealed record LinkedPlayerInfo(Guid Id, string FullName, string Club, string Position, PlayerLevel Level, ValidationStatus Status);

/// <summary>
/// Contenus déclarés par les joueurs (vidéos, matchs), file de validation des modérateurs
/// et vidéothèque consultable par le staff.
/// </summary>
public sealed class PlayerContentService
{
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mov", ".wmv", ".m4v", ".avi", ".mkv", ".webm" };
    public static IReadOnlyCollection<string> SupportedVideoExtensions => VideoExtensions;
    private static readonly UserRole[] StaffVideoRoles =
        { UserRole.Scout, UserRole.VideoAnalyst, UserRole.Manager, UserRole.Analyst, UserRole.DataModerator, UserRole.Admin, UserRole.SystemAdmin };
    private static readonly UserRole[] ModeratorRoles = { UserRole.DataModerator, UserRole.Admin, UserRole.SystemAdmin };
    private static readonly UserRole[] VideoLibraryRoles =
        { UserRole.Scout, UserRole.VideoAnalyst, UserRole.Manager, UserRole.Analyst, UserRole.DataModerator, UserRole.Admin, UserRole.SystemAdmin };

    private readonly DatabaseConnectionFactory _factory;
    private readonly ISessionService _sessions;
    private readonly UserRepository _users;
    private readonly string? _mediaRoot;

    /// <param name="mediaRoot">Dossier média : les vidéos soumises y sont copiées (sous-dossier Videos)
    /// et enregistrées en chemin relatif. Sans dossier, le chemin d'origine est conservé.</param>
    public PlayerContentService(DatabaseConnectionFactory factory, ISessionService sessions, UserRepository users, string? mediaRoot = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _mediaRoot = string.IsNullOrWhiteSpace(mediaRoot) ? null : Path.GetFullPath(mediaRoot);
    }

    /// <summary>Copie un fichier local dans le dossier média et retourne son chemin relatif.</summary>
    private string StoreInMediaRoot(string source)
    {
        if (_mediaRoot is null || Uri.TryCreate(source, UriKind.Absolute, out Uri? uri) && !uri.IsFile)
            return source;
        string full = Path.GetFullPath(source);
        string rootPrefix = Path.TrimEndingDirectorySeparator(_mediaRoot) + Path.DirectorySeparatorChar;
        if (full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            return Path.GetRelativePath(_mediaRoot, full);
        string relative = Path.Combine("Videos", $"{Guid.NewGuid():N}{Path.GetExtension(full).ToLowerInvariant()}");
        string target = Path.Combine(_mediaRoot, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(full, target);
        return relative;
    }

    /// <summary>Chemin lisible par le lecteur vidéo : les chemins relatifs partent du dossier média.</summary>
    private string ResolveSource(string stored)
    {
        if (_mediaRoot is null || string.IsNullOrWhiteSpace(stored) || Path.IsPathRooted(stored)
            || Uri.TryCreate(stored, UriKind.Absolute, out _))
            return stored;
        string full = Path.GetFullPath(Path.Combine(_mediaRoot, stored));
        string rootPrefix = Path.TrimEndingDirectorySeparator(_mediaRoot) + Path.DirectorySeparatorChar;
        return full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) ? full : stored;
    }

    private User Require(params UserRole[] roles)
    {
        var identity = _sessions.CurrentUser ?? throw new UnauthorizedAccessException("Une session active est nécessaire.");
        User actor = _users.FindById(identity.Id) ?? throw new UnauthorizedAccessException("Compte introuvable.");
        if (actor.Status != AccountStatus.Active || actor.Role != identity.Role || !roles.Contains(actor.Role))
            throw new UnauthorizedAccessException("Cette action n'est pas autorisée pour votre rôle.");
        return actor;
    }

    // ---------- Inscription d'un joueur amateur / semi-pro ----------

    /// <summary>
    /// Crée la fiche joueur d'un compte Player tout juste inscrit (en attente de validation).
    /// La fiche reste « en attente de vérification » jusqu'à la décision d'un modérateur.
    /// </summary>
    public Guid RegisterPlayerProfile(Guid userId, string fullName, PlayerLevel level, string club, string position, DateOnly birthDate)
    {
        User user = _users.FindById(userId) ?? throw new KeyNotFoundException("Compte introuvable.");
        if (user.Role != UserRole.Player || user.Status != AccountStatus.PendingValidation || user.LinkedPlayerId is not null)
            throw new InvalidOperationException("Ce compte ne peut pas recevoir de nouvelle fiche joueur.");
        if (!Enum.IsDefined(level)) throw new ArgumentOutOfRangeException(nameof(level));
        club = Clean(club, 100);
        position = Clean(position, 60);
        if (club.Length == 0 || position.Length == 0) throw new ArgumentException("Le club et le poste sont obligatoires.");

        Guid playerId = Guid.NewGuid();
        using var connection = _factory.CreateOpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Players(Id, ClubId, FullName, BirthDate, PrimaryPosition, StrongFoot, CurrentClub, Status, Level, SubmittedByUserId)
                VALUES($id, NULL, $name, $birth, $position, 'Right', $club, 0, $level, $user);
                """;
            insert.Parameters.AddWithValue("$id", playerId.ToString("D"));
            insert.Parameters.AddWithValue("$name", Clean(fullName, 100));
            insert.Parameters.AddWithValue("$birth", birthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$position", position);
            insert.Parameters.AddWithValue("$club", club);
            insert.Parameters.AddWithValue("$level", (int)level);
            insert.Parameters.AddWithValue("$user", userId.ToString("D"));
            insert.ExecuteNonQuery();
        }
        using (var link = connection.CreateCommand())
        {
            link.Transaction = transaction;
            link.CommandText = "UPDATE Users SET LinkedPlayerId=$p WHERE Id=$u AND LinkedPlayerId IS NULL;";
            link.Parameters.AddWithValue("$p", playerId.ToString("D"));
            link.Parameters.AddWithValue("$u", userId.ToString("D"));
            if (link.ExecuteNonQuery() != 1) throw new InvalidOperationException("Liaison du compte impossible.");
        }
        transaction.Commit();
        return playerId;
    }

    // ---------- Espace joueur ----------

    public LinkedPlayerInfo? GetMyPlayer()
    {
        User player = Require(UserRole.Player);
        if (player.LinkedPlayerId is not Guid id) return null;
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.Id, p.FullName, COALESCE(c.Name, p.CurrentClub), p.PrimaryPosition, p.Level, p.Status
            FROM Players p LEFT JOIN Clubs c ON c.Id = p.ClubId WHERE p.Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new LinkedPlayerInfo(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                (PlayerLevel)reader.GetInt32(4), (ValidationStatus)reader.GetInt32(5))
            : null;
    }

    public void SubmitVideo(string title, string source, string? description)
    {
        User user = Require(UserRole.Player);
        Guid playerId = user.LinkedPlayerId ?? throw new InvalidOperationException("Aucune fiche joueur n'est liée à ce compte.");
        title = Clean(title, 120);
        source = (source ?? string.Empty).Trim().Trim('"');
        if (title.Length == 0) throw new ArgumentException("Donnez un titre à la vidéo.");
        source = StoreInMediaRoot(NormalizeVideoSource(source));

        Exec("""
            INSERT INTO PlayerMedia(Id, PlayerId, FilePath, MediaType, Description, AddedAt, Status, SubmittedByUserId, Title)
            VALUES($id, $p, $path, 1, $desc, $now, 0, $u, $title);
            """, ("$id", Guid.NewGuid().ToString("D")), ("$p", playerId.ToString("D")), ("$path", source),
            ("$desc", (object?)NullIfEmpty(Clean(description, 500)) ?? DBNull.Value), ("$now", Now()),
            ("$u", user.Id.ToString("D")), ("$title", title));
    }

    /// <summary>
    /// Ajout d'une vidéo par le staff (scout, analyste vidéo, manager…) sur la fiche d'un joueur.
    /// Le staff étant de confiance, la vidéo est directement visible dans la vidéothèque.
    /// </summary>
    public void AddVideoForPlayer(Guid playerId, string title, string source, string? description)
    {
        User user = Require(StaffVideoRoles);
        if (playerId == Guid.Empty) throw new ArgumentException("Choisissez le joueur concerné.");
        title = Clean(title, 120);
        if (title.Length == 0) throw new ArgumentException("Donnez un titre à la vidéo.");
        source = StoreInMediaRoot(NormalizeVideoSource(source));
        Exec("""
            INSERT INTO PlayerMedia(Id, PlayerId, FilePath, MediaType, Description, AddedAt, Status, SubmittedByUserId, Title)
            VALUES($id, $p, $path, 1, $desc, $now, 1, $u, $title);
            """, ("$id", Guid.NewGuid().ToString("D")), ("$p", playerId.ToString("D")), ("$path", source),
            ("$desc", (object?)NullIfEmpty(Clean(description, 500)) ?? DBNull.Value), ("$now", Now()),
            ("$u", user.Id.ToString("D")), ("$title", title));
    }

    public bool CanAddVideosForPlayers
    {
        get
        {
            try { Require(StaffVideoRoles); return true; }
            catch { return false; }
        }
    }

    public static string NormalizeVideoSource(string source)
    {
        source = (source ?? string.Empty).Trim().Trim('"');
        if (source.Length == 0) throw new ArgumentException("Choisissez un fichier vidéo ou collez un lien (YouTube, TikTok…).");
        if (!Path.IsPathRooted(source))
        {
            // Lien en ligne : YouTube, TikTok, Instagram, Vimeo… (http est converti en https).
            if (Carreer_manager.Services.Players.VideoLinks.TryParse(source, out var link)) return link.Url;
            throw new ArgumentException("Indiquez un fichier vidéo (.mp4, .mov…) ou un lien (YouTube, TikTok…).");
        }
        string full = Path.GetFullPath(source);
        if (!VideoExtensions.Contains(Path.GetExtension(full))) throw new ArgumentException("Formats acceptés : " + string.Join(", ", VideoExtensions) + ".");
        if (!File.Exists(full)) throw new FileNotFoundException("Le fichier vidéo est introuvable.", full);
        return full;
    }

    public void SubmitMatch(SubmittedMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);
        User user = Require(UserRole.Player);
        Guid playerId = user.LinkedPlayerId ?? throw new InvalidOperationException("Aucune fiche joueur n'est liée à ce compte.");
        string home = Clean(match.HomeTeam, 100), away = Clean(match.AwayTeam, 100);
        if (home.Length == 0 || away.Length == 0) throw new ArgumentException("Indiquez les deux équipes.");
        if (string.Equals(home, away, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Les deux équipes doivent être différentes.");
        if (match.PlayedOn > DateOnly.FromDateTime(DateTime.Today)) throw new ArgumentException("Le match ne peut pas être dans le futur.");
        if (match.HomeScore < 0 || match.AwayScore < 0 || match.Goals < 0 || match.Assists < 0) throw new ArgumentException("Valeurs négatives interdites.");
        if (match.MinutesPlayed is < 0 or > 130) throw new ArgumentException("Minutes jouées entre 0 et 130.");

        Exec("""
            INSERT INTO SubmittedMatches(Id, PlayerId, SubmittedByUserId, CompetitionLabel, HomeTeam, AwayTeam, HomeScore, AwayScore,
                PlayedOn, MinutesPlayed, Goals, Assists, Notes, Status, CreatedAt)
            VALUES($id, $p, $u, $comp, $home, $away, $hs, $as, $date, $min, $g, $a, $notes, 0, $now);
            """, ("$id", match.Id.ToString("D")), ("$p", playerId.ToString("D")), ("$u", user.Id.ToString("D")),
            ("$comp", Clean(match.CompetitionLabel, 100)), ("$home", home), ("$away", away), ("$hs", match.HomeScore),
            ("$as", match.AwayScore), ("$date", match.PlayedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("$min", match.MinutesPlayed), ("$g", match.Goals), ("$a", match.Assists), ("$notes", Clean(match.Notes, 1000)), ("$now", Now()));
    }

    public IReadOnlyList<SubmittedMatch> GetMySubmittedMatches()
    {
        User user = Require(UserRole.Player);
        if (user.LinkedPlayerId is not Guid playerId) return Array.Empty<SubmittedMatch>();
        return QueryMatches("m.PlayerId = $p", ("$p", playerId.ToString("D")));
    }

    public IReadOnlyList<PlayerVideo> GetMyVideos()
    {
        User user = Require(UserRole.Player);
        if (user.LinkedPlayerId is not Guid playerId) return Array.Empty<PlayerVideo>();
        return QueryVideos("m.PlayerId = $p", 200, ("$p", playerId.ToString("D")));
    }

    // ---------- Vidéothèque ----------

    public IReadOnlyList<PlayerVideo> SearchVideos(string? text, PlayerLevel? level, string? position)
    {
        Require(VideoLibraryRoles);
        return QueryVideos("""
            m.Status = 1
            AND ($text = '' OR p.FullName LIKE '%' || $text || '%' OR COALESCE(c.Name, p.CurrentClub) LIKE '%' || $text || '%'
                 OR m.Title LIKE '%' || $text || '%' OR COALESCE(m.Description, '') LIKE '%' || $text || '%')
            AND ($level < 0 OR p.Level = $level)
            AND ($position = '' OR p.PrimaryPosition = $position)
            """, 300,
            ("$text", (text ?? string.Empty).Trim()), ("$level", level.HasValue ? (int)level.Value : -1), ("$position", (position ?? string.Empty).Trim()));
    }

    public IReadOnlyList<PlayerVideo> GetVerifiedVideosForPlayer(Guid playerId)
    {
        Require(VideoLibraryRoles);
        return QueryVideos("m.Status = 1 AND m.PlayerId = $p", 50, ("$p", playerId.ToString("D")));
    }

    public IReadOnlyList<string> GetPositions()
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT PrimaryPosition FROM Players WHERE PrimaryPosition <> '' ORDER BY 1;";
        using var reader = command.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    // ---------- Modération ----------

    public IReadOnlyList<PendingPlayerProfile> GetPendingPlayers()
    {
        Require(ModeratorRoles);
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.Id, p.FullName, COALESCE(c.Name, p.CurrentClub), p.PrimaryPosition, p.Level, p.BirthDate,
                   COALESCE(u.Email, ''), u.Id, u.Status, u.CreatedAt
            FROM Players p
            LEFT JOIN Clubs c ON c.Id = p.ClubId
            LEFT JOIN Users u ON u.LinkedPlayerId = p.Id
            WHERE p.Status = 0 AND p.SubmittedByUserId IS NOT NULL
            ORDER BY u.CreatedAt DESC, p.FullName
            LIMIT 200;
            """;
        using var reader = command.ExecuteReader();
        var result = new List<PendingPlayerProfile>();
        while (reader.Read())
        {
            DateOnly.TryParse(reader.GetString(5), CultureInfo.InvariantCulture, out DateOnly birth);
            result.Add(new PendingPlayerProfile(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), (PlayerLevel)reader.GetInt32(4), birth, reader.GetString(6),
                reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)),
                reader.IsDBNull(8) ? null : (AccountStatus)reader.GetInt32(8),
                reader.IsDBNull(9) ? null : ParseDate(reader.GetString(9))));
        }
        return result;
    }

    /// <summary>Confirme ou rejette la fiche ; le compte lié est activé ou suspendu en conséquence.</summary>
    public void ReviewPlayer(Guid playerId, bool approve)
    {
        Require(ModeratorRoles);
        using var connection = _factory.CreateOpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = "UPDATE Players SET Status=$s WHERE Id=$id AND Status=0;";
            update.Parameters.AddWithValue("$s", approve ? (int)ValidationStatus.Verified : (int)ValidationStatus.Rejected);
            update.Parameters.AddWithValue("$id", playerId.ToString("D"));
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Cette fiche a déjà été traitée.");
        }
        using (var account = connection.CreateCommand())
        {
            account.Transaction = transaction;
            account.CommandText = "UPDATE Users SET Status=$s, IsActive=$a WHERE LinkedPlayerId=$id AND Status=$pending;";
            account.Parameters.AddWithValue("$s", approve ? (int)AccountStatus.Active : (int)AccountStatus.Suspended);
            account.Parameters.AddWithValue("$a", approve ? 1 : 0);
            account.Parameters.AddWithValue("$id", playerId.ToString("D"));
            account.Parameters.AddWithValue("$pending", (int)AccountStatus.PendingValidation);
            account.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IReadOnlyList<PlayerVideo> GetPendingVideos()
    {
        Require(ModeratorRoles);
        return QueryVideos("m.Status = 0", 200);
    }

    public void ReviewVideo(Guid mediaId, bool approve)
    {
        Require(ModeratorRoles);
        int changed = Exec("UPDATE PlayerMedia SET Status=$s WHERE Id=$id AND Status=0;",
            ("$s", approve ? 1 : 2), ("$id", mediaId.ToString("D")));
        if (changed != 1) throw new InvalidOperationException("Cette vidéo a déjà été traitée.");
    }

    public IReadOnlyList<SubmittedMatch> GetPendingMatches()
    {
        Require(ModeratorRoles);
        return QueryMatches("m.Status = 0");
    }

    public void ReviewMatch(Guid matchId, bool approve, string? comment)
    {
        User moderator = Require(ModeratorRoles);
        int changed = Exec("""
            UPDATE SubmittedMatches SET Status=$s, ReviewedByUserId=$u, ReviewedAt=$now, ReviewComment=$c
            WHERE Id=$id AND Status=0;
            """, ("$s", approve ? 1 : 2), ("$u", moderator.Id.ToString("D")), ("$now", Now()),
            ("$c", Clean(comment, 500)), ("$id", matchId.ToString("D")));
        if (changed != 1) throw new InvalidOperationException("Ce match a déjà été traité.");
    }

    public (int Players, int Videos, int Matches) CountPending()
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT (SELECT COUNT(*) FROM Players WHERE Status=0 AND SubmittedByUserId IS NOT NULL),
                   (SELECT COUNT(*) FROM PlayerMedia WHERE Status=0),
                   (SELECT COUNT(*) FROM SubmittedMatches WHERE Status=0);
            """;
        using var reader = command.ExecuteReader();
        reader.Read();
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2));
    }

    // ---------- Requêtes ----------

    private IReadOnlyList<PlayerVideo> QueryVideos(string filter, int limit, params (string Name, object Value)[] parameters)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT m.Id, m.PlayerId, p.FullName, COALESCE(c.Name, p.CurrentClub), p.PrimaryPosition, p.Level,
                   m.Title, COALESCE(m.Description, ''), m.FilePath, m.Status, m.AddedAt
            FROM PlayerMedia m
            JOIN Players p ON p.Id = m.PlayerId
            LEFT JOIN Clubs c ON c.Id = p.ClubId
            WHERE m.MediaType = 1 AND {filter}
            ORDER BY m.AddedAt DESC
            LIMIT {limit};
            """;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        using var reader = command.ExecuteReader();
        var result = new List<PlayerVideo>();
        while (reader.Read())
        {
            string title = reader.GetString(6);
            string source = ResolveSource(reader.GetString(8));
            result.Add(new PlayerVideo
            {
                Id = Guid.Parse(reader.GetString(0)),
                PlayerId = Guid.Parse(reader.GetString(1)),
                PlayerName = reader.GetString(2),
                ClubName = reader.GetString(3),
                Position = reader.GetString(4),
                Level = (PlayerLevel)reader.GetInt32(5),
                Title = title.Length > 0 ? title : Path.GetFileNameWithoutExtension(source),
                Description = reader.GetString(7),
                Source = source,
                Status = (ValidationStatus)reader.GetInt32(9),
                AddedAt = ParseDate(reader.GetString(10))
            });
        }
        return result;
    }

    private IReadOnlyList<SubmittedMatch> QueryMatches(string filter, params (string Name, object Value)[] parameters)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT m.Id, m.PlayerId, p.FullName, m.SubmittedByUserId, m.CompetitionLabel, m.HomeTeam, m.AwayTeam,
                   m.HomeScore, m.AwayScore, m.PlayedOn, m.MinutesPlayed, m.Goals, m.Assists, m.Notes, m.Status,
                   m.ReviewComment, m.CreatedAt
            FROM SubmittedMatches m JOIN Players p ON p.Id = m.PlayerId
            WHERE {filter}
            ORDER BY m.PlayedOn DESC, m.CreatedAt DESC
            LIMIT 200;
            """;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        using var reader = command.ExecuteReader();
        var result = new List<SubmittedMatch>();
        while (reader.Read())
        {
            result.Add(new SubmittedMatch
            {
                Id = Guid.Parse(reader.GetString(0)),
                PlayerId = Guid.Parse(reader.GetString(1)),
                PlayerName = reader.GetString(2),
                SubmittedByUserId = Guid.Parse(reader.GetString(3)),
                CompetitionLabel = reader.GetString(4),
                HomeTeam = reader.GetString(5),
                AwayTeam = reader.GetString(6),
                HomeScore = reader.GetInt32(7),
                AwayScore = reader.GetInt32(8),
                PlayedOn = DateOnly.Parse(reader.GetString(9), CultureInfo.InvariantCulture),
                MinutesPlayed = reader.GetInt32(10),
                Goals = reader.GetInt32(11),
                Assists = reader.GetInt32(12),
                Notes = reader.GetString(13),
                Status = (ValidationStatus)reader.GetInt32(14),
                ReviewComment = reader.GetString(15),
                CreatedAt = ParseDate(reader.GetString(16))
            });
        }
        return result;
    }

    private int Exec(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command.ExecuteNonQuery();
    }

    private static string Clean(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length > max ? text[..max] : text;
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
    private static string Now() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
