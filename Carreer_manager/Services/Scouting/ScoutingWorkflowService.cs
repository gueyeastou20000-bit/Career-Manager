using UserRole = Carreer_manager.Domain.Enums.UserRole;
using System.Globalization;
using System.Text;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Services.Scouting;

public sealed record ScoutDirectoryEntry(Guid Id, string FullName, string Email, bool HasOpenEngagement);
public sealed record ScoutablePlayer(Guid Id, string FullName, string Club, string Position, PlayerLevel Level, ValidationStatus Status)
{
    public string Display => $"{FullName} — {Position} · {Club}";
}

/// <summary>
/// Règles métier de la relation Manager-Scout :
/// le Manager propose un accord, le Scout l'accepte ou le refuse,
/// puis rédige des dossiers joueurs qu'il envoie au Manager de l'accord.
/// </summary>
public sealed class ScoutingWorkflowService
{
    private const int MaxText = 4000;
    private readonly DatabaseConnectionFactory _factory;
    private readonly ISessionService _sessions;
    private readonly UserRepository _users;

    public ScoutingWorkflowService(DatabaseConnectionFactory factory, ISessionService sessions, UserRepository users)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    // ---------- Identité ----------

    public User? CurrentActor()
    {
        var identity = _sessions.CurrentUser;
        if (identity is null || !identity.IsActive) return null;
        User? persisted = _users.FindById(identity.Id);
        if (persisted is null || persisted.Status != AccountStatus.Active || persisted.Role != identity.Role) return null;
        return persisted;
    }

    private User Require(params UserRole[] roles)
    {
        User actor = CurrentActor() ?? throw new UnauthorizedAccessException("Une session active est nécessaire.");
        if (!roles.Contains(actor.Role))
            throw new UnauthorizedAccessException("Cette action n'est pas autorisée pour votre rôle.");
        return actor;
    }

    // ---------- Accords ----------

    public IReadOnlyList<ScoutDirectoryEntry> GetScoutDirectory()
    {
        User manager = Require(UserRole.Manager);
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.Id, u.FullName, u.Email,
                   EXISTS(SELECT 1 FROM ScoutEngagements e
                          WHERE e.ScoutId = u.Id AND e.ManagerId = $manager AND e.Status IN (0, 1))
            FROM Users u
            WHERE u.M3Role = $scoutRole AND u.Status = $active
            ORDER BY u.FullName COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$manager", manager.Id.ToString("D"));
        command.Parameters.AddWithValue("$scoutRole", (int)UserRole.Scout);
        command.Parameters.AddWithValue("$active", (int)AccountStatus.Active);
        using var reader = command.ExecuteReader();
        var result = new List<ScoutDirectoryEntry>();
        while (reader.Read())
            result.Add(new ScoutDirectoryEntry(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2), reader.GetInt64(3) == 1));
        return result;
    }

    public ScoutEngagement ProposeEngagement(Guid scoutId, string mission, string contractTerms, string whatsAppContact)
    {
        User manager = Require(UserRole.Manager);
        mission = Clean(mission, 1000);
        contractTerms = Clean(contractTerms, 1000);
        whatsAppContact = Clean(whatsAppContact, 40);
        if (mission.Length == 0) throw new ArgumentException("Décrivez la mission confiée au scout.");
        User scout = _users.FindById(scoutId) ?? throw new KeyNotFoundException("Scout introuvable.");
        if (scout.Role != UserRole.Scout || scout.Status != AccountStatus.Active)
            throw new InvalidOperationException("Ce compte n'est pas un scout actif.");

        using var connection = _factory.CreateOpenConnection();
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM ScoutEngagements WHERE ManagerId=$m AND ScoutId=$s AND Status IN (0,1);";
            check.Parameters.AddWithValue("$m", manager.Id.ToString("D"));
            check.Parameters.AddWithValue("$s", scoutId.ToString("D"));
            if (Convert.ToInt64(check.ExecuteScalar()) > 0)
                throw new InvalidOperationException("Une proposition ou un accord est déjà en cours avec ce scout.");
        }

        var engagement = new ScoutEngagement
        {
            ManagerId = manager.Id, ScoutId = scoutId, ManagerName = manager.FullName, ScoutName = scout.FullName,
            Mission = mission, ContractTerms = contractTerms, WhatsAppContact = whatsAppContact
        };
        using var insert = connection.CreateCommand();
        insert.CommandText = """
            INSERT INTO ScoutEngagements(Id, ManagerId, ScoutId, Mission, ContractTerms, WhatsAppContact, Status, CreatedAt)
            VALUES($id, $m, $s, $mission, $terms, $wa, 0, $created);
            """;
        insert.Parameters.AddWithValue("$id", engagement.Id.ToString("D"));
        insert.Parameters.AddWithValue("$m", manager.Id.ToString("D"));
        insert.Parameters.AddWithValue("$s", scoutId.ToString("D"));
        insert.Parameters.AddWithValue("$mission", mission);
        insert.Parameters.AddWithValue("$terms", contractTerms);
        insert.Parameters.AddWithValue("$wa", whatsAppContact);
        insert.Parameters.AddWithValue("$created", engagement.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
        return engagement;
    }

    public IReadOnlyList<ScoutEngagement> GetMyEngagements()
    {
        User actor = Require(UserRole.Manager, UserRole.Scout, UserRole.Admin, UserRole.SystemAdmin);
        string column = actor.Role == UserRole.Manager ? "e.ManagerId" : "e.ScoutId";
        if (actor.Role is UserRole.Admin or UserRole.SystemAdmin) column = "$actor"; // administrateur : tous les accords
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT e.Id, e.ManagerId, e.ScoutId, m.FullName, s.FullName, e.Mission, e.ContractTerms,
                   e.WhatsAppContact, e.Status, e.CreatedAt, e.RespondedAt
            FROM ScoutEngagements e
            JOIN Users m ON m.Id = e.ManagerId
            JOIN Users s ON s.Id = e.ScoutId
            WHERE {column} = $actor
            ORDER BY CASE e.Status WHEN 0 THEN 0 WHEN 1 THEN 1 ELSE 2 END, e.CreatedAt DESC;
            """;
        command.Parameters.AddWithValue("$actor", actor.Id.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<ScoutEngagement>();
        while (reader.Read())
        {
            result.Add(new ScoutEngagement
            {
                Id = Guid.Parse(reader.GetString(0)),
                ManagerId = Guid.Parse(reader.GetString(1)),
                ScoutId = Guid.Parse(reader.GetString(2)),
                ManagerName = reader.GetString(3),
                ScoutName = reader.GetString(4),
                Mission = reader.GetString(5),
                ContractTerms = reader.GetString(6),
                WhatsAppContact = reader.GetString(7),
                Status = (EngagementStatus)reader.GetInt32(8),
                CreatedAt = ParseDate(reader.GetString(9)),
                RespondedAt = reader.IsDBNull(10) ? null : ParseDate(reader.GetString(10))
            });
        }
        return result;
    }

    /// <summary>Le scout accepte ou refuse une proposition qui lui est adressée.</summary>
    public void RespondToEngagement(Guid engagementId, bool accept)
    {
        User scout = Require(UserRole.Scout);
        int changed = Exec("""
            UPDATE ScoutEngagements SET Status=$status, RespondedAt=$now
            WHERE Id=$id AND ScoutId=$scout AND Status=0;
            """, ("$status", accept ? 1 : 2), ("$now", Now()), ("$id", engagementId.ToString("D")), ("$scout", scout.Id.ToString("D")));
        if (changed != 1) throw new InvalidOperationException("Cette proposition n'est plus en attente.");
    }

    /// <summary>Le Manager retire une proposition ou met fin à un accord actif.</summary>
    public void EndEngagement(Guid engagementId)
    {
        User manager = Require(UserRole.Manager);
        int changed = Exec("""
            UPDATE ScoutEngagements SET Status=3, RespondedAt=COALESCE(RespondedAt, $now)
            WHERE Id=$id AND ManagerId=$manager AND Status IN (0, 1);
            """, ("$now", Now()), ("$id", engagementId.ToString("D")), ("$manager", manager.Id.ToString("D")));
        if (changed != 1) throw new InvalidOperationException("Cet accord est déjà clos.");
    }

    public bool ScoutHasActiveEngagement()
    {
        User? actor = CurrentActor();
        if (actor is null || actor.Role != UserRole.Scout) return false;
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ScoutEngagements WHERE ScoutId=$s AND Status=1;";
        command.Parameters.AddWithValue("$s", actor.Id.ToString("D"));
        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }

    // ---------- Joueurs observables ----------

    /// <summary>Un scout sous accord actif observe le marché : tous les joueurs non rejetés.</summary>
    public IReadOnlyList<ScoutablePlayer> SearchScoutablePlayers(string? name, int limit = 200)
    {
        Require(UserRole.Scout);
        if (!ScoutHasActiveEngagement())
            throw new UnauthorizedAccessException("Acceptez d'abord une proposition d'un manager pour observer des joueurs.");
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.Id, p.FullName, COALESCE(c.Name, p.CurrentClub), p.PrimaryPosition, p.Level, p.Status
            FROM Players p LEFT JOIN Clubs c ON c.Id = p.ClubId
            WHERE p.Status <> 2 AND ($name = '' OR p.FullName LIKE '%' || $name || '%' OR COALESCE(c.Name, p.CurrentClub) LIKE '%' || $name || '%')
            ORDER BY p.FullName COLLATE NOCASE
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$name", (name ?? string.Empty).Trim());
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));
        using var reader = command.ExecuteReader();
        var result = new List<ScoutablePlayer>();
        while (reader.Read())
            result.Add(new ScoutablePlayer(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), (PlayerLevel)reader.GetInt32(4), (ValidationStatus)reader.GetInt32(5)));
        return result;
    }

    /// <summary>Résumé chiffré récupéré automatiquement depuis les données de l'application.</summary>
    public string BuildStatsSnapshot(Guid playerId)
    {
        Require(UserRole.Scout, UserRole.Manager, UserRole.Admin, UserRole.SystemAdmin);
        using var connection = _factory.CreateOpenConnection();
        var text = new StringBuilder();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT m.Season, COUNT(*), SUM(mp.MinutesPlayed), SUM(mp.Goals), SUM(mp.Assists),
                       SUM(mp.Shots), SUM(mp.PassesCompleted), SUM(mp.PassesAttempted), SUM(mp.Tackles), SUM(mp.Interceptions)
                FROM MatchPerformances mp JOIN Matches m ON m.Id = mp.MatchId
                WHERE mp.PlayerId = $p AND mp.MinutesPlayed > 0
                GROUP BY m.Season ORDER BY m.Season DESC;
                """;
            command.Parameters.AddWithValue("$p", playerId.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                int attempted = reader.GetInt32(7);
                string passes = attempted > 0 ? $"{100.0 * reader.GetInt32(6) / attempted:0}% passes réussies" : "passes : n/d";
                text.AppendLine(CultureInfo.GetCultureInfo("fr-FR"), $"Saison {reader.GetString(0)} : {reader.GetInt32(1)} matchs, {reader.GetInt32(2)} min, {reader.GetInt32(3)} buts, {reader.GetInt32(4)} passes D, {reader.GetInt32(5)} tirs, {passes}, {reader.GetInt32(8)} tacles, {reader.GetInt32(9)} interceptions.");
            }
        }
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*), AVG(Overall) FROM PlayerMatchRatings r
                WHERE r.PlayerId = $p AND NOT EXISTS (SELECT 1 FROM PlayerMatchRatings n WHERE n.SupersedesRatingId = r.Id);
                """;
            command.Parameters.AddWithValue("$p", playerId.ToString("D"));
            using var reader = command.ExecuteReader();
            if (reader.Read() && reader.GetInt64(0) > 0)
                text.AppendLine(CultureInfo.GetCultureInfo("fr-FR"), $"Note moyenne : {reader.GetDouble(1):0.0}/10 sur {reader.GetInt64(0)} évaluations.");
        }
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*), SUM(MinutesPlayed), SUM(Goals), SUM(Assists) FROM SubmittedMatches
                WHERE PlayerId = $p AND Status = 1;
                """;
            command.Parameters.AddWithValue("$p", playerId.ToString("D"));
            using var reader = command.ExecuteReader();
            if (reader.Read() && reader.GetInt64(0) > 0)
                text.AppendLine(CultureInfo.GetCultureInfo("fr-FR"), $"Matchs amateurs validés : {reader.GetInt64(0)} matchs, {reader.GetInt64(1)} min, {reader.GetInt64(2)} buts, {reader.GetInt64(3)} passes D.");
        }
        return text.Length == 0 ? "Aucune statistique enregistrée pour ce joueur." : text.ToString().TrimEnd();
    }

    // ---------- Dossiers ----------

    public IReadOnlyList<ScoutDossier> GetMyDossiers()
    {
        User actor = Require(UserRole.Scout, UserRole.Manager, UserRole.Admin, UserRole.SystemAdmin);
        string filter = actor.Role switch
        {
            UserRole.Scout => "r.AuthorId = $actor",
            UserRole.Admin or UserRole.SystemAdmin => "$actor = $actor", // administrateur : tous les dossiers
            _ => "r.ManagerId = $actor AND r.ReportStatus = 1"
        };
        return QueryDossiers(filter, ("$actor", actor.Id.ToString("D")));
    }

    public ScoutDossier SaveDraft(ScoutDossier dossier)
    {
        ArgumentNullException.ThrowIfNull(dossier);
        User scout = Require(UserRole.Scout);
        if (dossier.PlayerId == Guid.Empty) throw new ArgumentException("Choisissez le joueur observé.");
        if (dossier.EngagementId is not Guid engagementId) throw new ArgumentException("Choisissez l'accord (manager destinataire).");
        foreach (int rating in new[] { dossier.TechnicalRating, dossier.TacticalRating, dossier.PhysicalRating, dossier.MentalRating })
            if (rating is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(dossier), "Les notes vont de 1 à 10.");

        using var connection = _factory.CreateOpenConnection();
        Guid managerId;
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT ManagerId FROM ScoutEngagements WHERE Id=$id AND ScoutId=$s AND Status=1;";
            check.Parameters.AddWithValue("$id", engagementId.ToString("D"));
            check.Parameters.AddWithValue("$s", scout.Id.ToString("D"));
            managerId = check.ExecuteScalar() is string m ? Guid.Parse(m)
                : throw new UnauthorizedAccessException("L'accord choisi n'est pas actif.");
        }
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT COUNT(*) FROM Players WHERE Id=$p AND Status <> 2;";
            check.Parameters.AddWithValue("$p", dossier.PlayerId.ToString("D"));
            if (Convert.ToInt64(check.ExecuteScalar()) != 1) throw new KeyNotFoundException("Joueur introuvable.");
        }

        bool exists;
        using (var check = connection.CreateCommand())
        {
            check.CommandText = "SELECT AuthorId, ReportStatus FROM ScoutingReports WHERE Id=$id;";
            check.Parameters.AddWithValue("$id", dossier.Id.ToString("D"));
            using var reader = check.ExecuteReader();
            exists = reader.Read();
            if (exists && (Guid.Parse(reader.GetString(0)) != scout.Id || reader.GetInt32(1) != 0))
                throw new InvalidOperationException("Ce dossier a déjà été envoyé et ne peut plus être modifié.");
        }

        using var command = connection.CreateCommand();
        command.CommandText = exists
            ? """
              UPDATE ScoutingReports SET PlayerId=$player, EngagementId=$eng, ManagerId=$manager, Title=$title,
                  TechnicalRating=$tech, TacticalRating=$tact, PhysicalRating=$phys, MentalRating=$ment,
                  QualitativeNotes=$summary, Strengths=$str, Weaknesses=$weak, VideoAnalysis=$video,
                  StatsSnapshot=$stats, Verdict=$verdict
              WHERE Id=$id AND AuthorId=$author AND ReportStatus=0;
              """
            : """
              INSERT INTO ScoutingReports(Id, PlayerId, AuthorId, CreatedAt, TechnicalRating, TacticalRating, PhysicalRating,
                  MentalRating, QualitativeNotes, EngagementId, ManagerId, Title, Strengths, Weaknesses, VideoAnalysis,
                  StatsSnapshot, Verdict, ReportStatus)
              VALUES($id, $player, $author, $created, $tech, $tact, $phys, $ment, $summary, $eng, $manager, $title,
                  $str, $weak, $video, $stats, $verdict, 0);
              """;
        command.Parameters.AddWithValue("$id", dossier.Id.ToString("D"));
        command.Parameters.AddWithValue("$player", dossier.PlayerId.ToString("D"));
        command.Parameters.AddWithValue("$author", scout.Id.ToString("D"));
        command.Parameters.AddWithValue("$created", dossier.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$eng", engagementId.ToString("D"));
        command.Parameters.AddWithValue("$manager", managerId.ToString("D"));
        command.Parameters.AddWithValue("$title", Clean(dossier.Title, 200));
        command.Parameters.AddWithValue("$tech", dossier.TechnicalRating);
        command.Parameters.AddWithValue("$tact", dossier.TacticalRating);
        command.Parameters.AddWithValue("$phys", dossier.PhysicalRating);
        command.Parameters.AddWithValue("$ment", dossier.MentalRating);
        command.Parameters.AddWithValue("$summary", Clean(dossier.Summary, MaxText));
        command.Parameters.AddWithValue("$str", Clean(dossier.Strengths, MaxText));
        command.Parameters.AddWithValue("$weak", Clean(dossier.Weaknesses, MaxText));
        command.Parameters.AddWithValue("$video", Clean(dossier.VideoAnalysis, MaxText));
        command.Parameters.AddWithValue("$stats", Clean(dossier.StatsSnapshot, MaxText));
        command.Parameters.AddWithValue("$verdict", (int)dossier.Verdict);
        command.ExecuteNonQuery();
        dossier.AuthorId = scout.Id;
        dossier.ManagerId = managerId;
        return dossier;
    }

    public void SendDossier(Guid dossierId)
    {
        User scout = Require(UserRole.Scout);
        int changed = Exec("""
            UPDATE ScoutingReports SET ReportStatus=1, SentAt=$now
            WHERE Id=$id AND AuthorId=$author AND ReportStatus=0
              AND length(trim(QualitativeNotes)) > 0
              AND EXISTS (SELECT 1 FROM ScoutEngagements e WHERE e.Id = ScoutingReports.EngagementId AND e.Status = 1);
            """, ("$now", Now()), ("$id", dossierId.ToString("D")), ("$author", scout.Id.ToString("D")));
        if (changed != 1)
            throw new InvalidOperationException("Envoi impossible : enregistrez d'abord le dossier avec un avis général, sous un accord actif.");
    }

    public void SetManagerFeedback(Guid dossierId, string feedback)
    {
        User manager = Require(UserRole.Manager);
        int changed = Exec("UPDATE ScoutingReports SET ManagerFeedback=$f WHERE Id=$id AND ManagerId=$m AND ReportStatus=1;",
            ("$f", Clean(feedback, 1000)), ("$id", dossierId.ToString("D")), ("$m", manager.Id.ToString("D")));
        if (changed != 1) throw new InvalidOperationException("Dossier introuvable.");
    }

    private IReadOnlyList<ScoutDossier> QueryDossiers(string filter, params (string Name, object Value)[] parameters)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT r.Id, r.PlayerId, p.FullName, COALESCE(c.Name, p.CurrentClub), r.AuthorId, a.FullName, r.EngagementId,
                   r.ManagerId, r.CreatedAt, r.Title, r.TechnicalRating, r.TacticalRating, r.PhysicalRating, r.MentalRating,
                   r.StatsSnapshot, r.VideoAnalysis, r.Strengths, r.Weaknesses, r.QualitativeNotes, r.Verdict,
                   r.ReportStatus, r.SentAt, r.ManagerFeedback
            FROM ScoutingReports r
            JOIN Players p ON p.Id = r.PlayerId
            LEFT JOIN Clubs c ON c.Id = p.ClubId
            JOIN Users a ON a.Id = r.AuthorId
            WHERE {filter}
            ORDER BY COALESCE(r.SentAt, r.CreatedAt) DESC
            LIMIT 200;
            """;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        using var reader = command.ExecuteReader();
        var result = new List<ScoutDossier>();
        while (reader.Read())
        {
            result.Add(new ScoutDossier
            {
                Id = Guid.Parse(reader.GetString(0)),
                PlayerId = Guid.Parse(reader.GetString(1)),
                PlayerName = reader.GetString(2),
                PlayerClub = reader.GetString(3),
                AuthorId = Guid.Parse(reader.GetString(4)),
                AuthorName = reader.GetString(5),
                EngagementId = reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)),
                ManagerId = reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)),
                CreatedAt = ParseDate(reader.GetString(8)),
                Title = reader.GetString(9),
                TechnicalRating = reader.GetInt32(10),
                TacticalRating = reader.GetInt32(11),
                PhysicalRating = reader.GetInt32(12),
                MentalRating = reader.GetInt32(13),
                StatsSnapshot = reader.GetString(14),
                VideoAnalysis = reader.GetString(15),
                Strengths = reader.GetString(16),
                Weaknesses = reader.GetString(17),
                Summary = reader.GetString(18),
                Verdict = (ScoutVerdict)reader.GetInt32(19),
                Status = (ScoutReportStatus)reader.GetInt32(20),
                SentAt = reader.IsDBNull(21) ? null : ParseDate(reader.GetString(21)),
                ManagerFeedback = reader.GetString(22)
            });
        }
        return result;
    }

    // ---------- Utilitaires ----------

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

    private static string Now() => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseDate(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
