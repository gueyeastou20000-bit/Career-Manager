using Carreer_manager.Auth.Security;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Data;

/// <summary>
/// Peuple la base avec un jeu de données fictives cohérentes (ligues, clubs, compétitions, joueurs et comptes multi-rôles).
/// Exécution idempotente : n'insère que les éléments absents.
/// </summary>
public sealed class MockDataSeeder
{
    public static readonly Guid LeagueLigue1Id = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid LeaguePremierLeagueId = Guid.Parse("11111111-1111-1111-1111-111111111102");
    public static readonly Guid LeagueLaLigaId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    public static readonly Guid LeagueSerieAId = Guid.Parse("11111111-1111-1111-1111-111111111104");
    public static readonly Guid LeagueLigue2Id = Guid.Parse("11111111-1111-1111-1111-111111111105");

    public static readonly Guid ClubPsgId = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid ClubOmId = Guid.Parse("22222222-2222-2222-2222-222222222202");
    public static readonly Guid ClubMonacoId = Guid.Parse("22222222-2222-2222-2222-222222222203");
    public static readonly Guid ClubLyonId = Guid.Parse("22222222-2222-2222-2222-222222222204");
    public static readonly Guid ClubArsenalId = Guid.Parse("22222222-2222-2222-2222-222222222205");
    public static readonly Guid ClubLiverpoolId = Guid.Parse("22222222-2222-2222-2222-222222222206");
    public static readonly Guid ClubRealMadridId = Guid.Parse("22222222-2222-2222-2222-222222222207");
    public static readonly Guid ClubBarcelonaId = Guid.Parse("22222222-2222-2222-2222-222222222208");
    public static readonly Guid ClubInterId = Guid.Parse("22222222-2222-2222-2222-222222222209");
    public static readonly Guid ClubAsseId = Guid.Parse("22222222-2222-2222-2222-222222222210");

    public static readonly Guid CompLigue1Id = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid CompCoupeDeFranceId = Guid.Parse("33333333-3333-3333-3333-333333333302");
    public static readonly Guid CompChampionsLeagueId = Guid.Parse("33333333-3333-3333-3333-333333333303");
    public static readonly Guid CompPremierLeagueId = Guid.Parse("33333333-3333-3333-3333-333333333304");
    public static readonly Guid CompLaLigaId = Guid.Parse("33333333-3333-3333-3333-333333333305");
    public static readonly Guid CompU21TournamentId = Guid.Parse("33333333-3333-3333-3333-333333333306");

    public static readonly Guid DemoPlayerId = Guid.Parse("44444444-4444-4444-4444-444444444401");

    private readonly DbConnectionFactory _factory;
    private readonly UserRepository _users;
    private readonly LeagueRepository _leagues;
    private readonly ClubRepository _clubs;
    private readonly CompetitionRepository _competitions;
    private readonly IPasswordHasher _hasher;

    public MockDataSeeder(
        DbConnectionFactory factory,
        UserRepository users,
        LeagueRepository leagues,
        ClubRepository clubs,
        CompetitionRepository competitions,
        IPasswordHasher hasher)
    {
        _factory = factory;
        _users = users;
        _leagues = leagues;
        _clubs = clubs;
        _competitions = competitions;
        _hasher = hasher;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedLeaguesAsync(ct);
        await SeedClubsAsync(ct);
        await SeedCompetitionsAsync(ct);
        await SeedPlayersAsync(ct);
        await SeedUsersAsync(ct);
    }

    private async Task SeedLeaguesAsync(CancellationToken ct)
    {
        var existing = await _leagues.GetAllAsync(ct);
        if (existing.Count > 0) return;

        var items = new[]
        {
            new League { Id = LeagueLigue1Id, Name = "Ligue 1 McDonald's", Country = "France", Tier = 1 },
            new League { Id = LeaguePremierLeagueId, Name = "Premier League", Country = "Angleterre", Tier = 1 },
            new League { Id = LeagueLaLigaId, Name = "LaLiga EA Sports", Country = "Espagne", Tier = 1 },
            new League { Id = LeagueSerieAId, Name = "Serie A Enilive", Country = "Italie", Tier = 1 },
            new League { Id = LeagueLigue2Id, Name = "Ligue 2 BKT", Country = "France", Tier = 2 }
        };

        foreach (var l in items)
        {
            await _leagues.AddAsync(l, ct);
        }
    }

    private async Task SeedClubsAsync(CancellationToken ct)
    {
        var existing = await _clubs.GetAllAsync(ct);
        if (existing.Count > 0) return;

        var items = new[]
        {
            new Club { Id = ClubPsgId, LeagueId = LeagueLigue1Id, Name = "Paris Saint-Germain", Country = "France", City = "Paris" },
            new Club { Id = ClubOmId, LeagueId = LeagueLigue1Id, Name = "Olympique de Marseille", Country = "France", City = "Marseille" },
            new Club { Id = ClubMonacoId, LeagueId = LeagueLigue1Id, Name = "AS Monaco", Country = "Monaco", City = "Fontvieille" },
            new Club { Id = ClubLyonId, LeagueId = LeagueLigue1Id, Name = "Olympique Lyonnais", Country = "France", City = "Lyon" },
            new Club { Id = ClubArsenalId, LeagueId = LeaguePremierLeagueId, Name = "Arsenal FC", Country = "Angleterre", City = "Londres" },
            new Club { Id = ClubLiverpoolId, LeagueId = LeaguePremierLeagueId, Name = "Liverpool FC", Country = "Angleterre", City = "Liverpool" },
            new Club { Id = ClubRealMadridId, LeagueId = LeagueLaLigaId, Name = "Real Madrid CF", Country = "Espagne", City = "Madrid" },
            new Club { Id = ClubBarcelonaId, LeagueId = LeagueLaLigaId, Name = "FC Barcelona", Country = "Espagne", City = "Barcelone" },
            new Club { Id = ClubInterId, LeagueId = LeagueSerieAId, Name = "Inter Milan", Country = "Italie", City = "Milan" },
            new Club { Id = ClubAsseId, LeagueId = LeagueLigue2Id, Name = "AS Saint-Étienne", Country = "France", City = "Saint-Étienne" }
        };

        foreach (var c in items)
        {
            await _clubs.AddAsync(c, ct);
        }
    }

    private async Task SeedCompetitionsAsync(CancellationToken ct)
    {
        var existing = await _competitions.GetAllAsync(ct);
        if (existing.Count > 0) return;

        var items = new[]
        {
            new Competition
            {
                Id = CompLigue1Id,
                LeagueId = LeagueLigue1Id,
                Name = "Championnat de France Ligue 1",
                Season = "2025-2026",
                Type = CompetitionType.League,
                Country = "France",
                StartDate = new DateOnly(2025, 8, 15),
                EndDate = new DateOnly(2026, 5, 23),
                IsActive = true
            },
            new Competition
            {
                Id = CompCoupeDeFranceId,
                LeagueId = LeagueLigue1Id,
                Name = "Coupe de France",
                Season = "2025-2026",
                Type = CompetitionType.NationalCup,
                Country = "France",
                StartDate = new DateOnly(2025, 11, 15),
                EndDate = new DateOnly(2026, 5, 30),
                IsActive = true
            },
            new Competition
            {
                Id = CompChampionsLeagueId,
                LeagueId = null,
                Name = "UEFA Champions League",
                Season = "2025-2026",
                Type = CompetitionType.ContinentalCup,
                Country = "Europe",
                StartDate = new DateOnly(2025, 9, 16),
                EndDate = new DateOnly(2026, 5, 31),
                IsActive = true
            },
            new Competition
            {
                Id = CompPremierLeagueId,
                LeagueId = LeaguePremierLeagueId,
                Name = "Premier League Championship",
                Season = "2025-2026",
                Type = CompetitionType.League,
                Country = "Angleterre",
                StartDate = new DateOnly(2025, 8, 16),
                EndDate = new DateOnly(2026, 5, 24),
                IsActive = true
            },
            new Competition
            {
                Id = CompLaLigaId,
                LeagueId = LeagueLaLigaId,
                Name = "Campeonato Nacional de Liga",
                Season = "2025-2026",
                Type = CompetitionType.League,
                Country = "Espagne",
                StartDate = new DateOnly(2025, 8, 17),
                EndDate = new DateOnly(2026, 5, 24),
                IsActive = true
            },
            new Competition
            {
                Id = CompU21TournamentId,
                LeagueId = null,
                Name = "Tournoi International Espoirs U21",
                Season = "2026",
                Type = CompetitionType.FriendlyTournament,
                Country = "France",
                StartDate = new DateOnly(2026, 6, 1),
                EndDate = new DateOnly(2026, 6, 14),
                IsActive = true
            }
        };

        foreach (var cp in items)
        {
            await _competitions.AddAsync(cp, ct);
        }

        // Participations explicites aux compétitions
        foreach (var clubId in new[] { ClubPsgId, ClubOmId, ClubMonacoId, ClubLyonId })
        {
            await _competitions.AssignClubAsync(CompLigue1Id, clubId, ct);
            await _competitions.AssignClubAsync(CompCoupeDeFranceId, clubId, ct);
        }
        await _competitions.AssignClubAsync(CompCoupeDeFranceId, ClubAsseId, ct);

        foreach (var clubId in new[] { ClubPsgId, ClubMonacoId, ClubArsenalId, ClubLiverpoolId, ClubRealMadridId, ClubBarcelonaId, ClubInterId })
        {
            await _competitions.AssignClubAsync(CompChampionsLeagueId, clubId, ct);
        }

        foreach (var clubId in new[] { ClubArsenalId, ClubLiverpoolId })
        {
            await _competitions.AssignClubAsync(CompPremierLeagueId, clubId, ct);
        }

        foreach (var clubId in new[] { ClubRealMadridId, ClubBarcelonaId })
        {
            await _competitions.AssignClubAsync(CompLaLigaId, clubId, ct);
        }

        foreach (var clubId in new[] { ClubPsgId, ClubLyonId, ClubArsenalId, ClubBarcelonaId })
        {
            await _competitions.AssignClubAsync(CompU21TournamentId, clubId, ct);
        }
    }

    private async Task SeedPlayersAsync(CancellationToken ct)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);

        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(1) FROM Players";
        if (Convert.ToInt64(await check.ExecuteScalarAsync(ct)) > 0) return;

        using var insert = conn.CreateCommand();
        insert.CommandText = @"
            INSERT INTO Players (Id, ClubId, FullName, BirthDate, PrimaryPosition, StrongFoot, CurrentClub, Status)
            VALUES ($id, $clubId, $name, $dob, $pos, $foot, $clubName, $status)";
        insert.Parameters.AddWithValue("$id", DemoPlayerId.ToString());
        insert.Parameters.AddWithValue("$clubId", ClubPsgId.ToString());
        insert.Parameters.AddWithValue("$name", "Lucas Moreau");
        insert.Parameters.AddWithValue("$dob", "2003-04-18");
        insert.Parameters.AddWithValue("$pos", "Milieu relayeur");
        insert.Parameters.AddWithValue("$foot", "Right");
        insert.Parameters.AddWithValue("$clubName", "Paris Saint-Germain");
        insert.Parameters.AddWithValue("$status", (int)ValidationStatus.Validated);
        await insert.ExecuteNonQueryAsync(ct);
    }

    private async Task SeedUsersAsync(CancellationToken ct)
    {
        string defaultDemoHash = _hasher.Hash("Demo@1234");
        string adminHash = _hasher.Hash("Admin@1234");
        var now = DateTimeOffset.UtcNow;

        var demoUsers = new (User User, Guid[] ExtraClubs)[]
        {
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555501"),
                FullName = "Administrateur Principal",
                Email = "admin@careermanager.local",
                PasswordHash = adminHash,
                Role = UserRole.Admin,
                Status = AccountStatus.Active,
                CreatedAt = now.AddDays(-30),
                EmailVerifiedAt = now.AddDays(-30)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555502"),
                FullName = "Super Admin Système",
                Email = "sysadmin@careermanager.local",
                PasswordHash = adminHash,
                Role = UserRole.SystemAdmin,
                Status = AccountStatus.Active,
                CreatedAt = now.AddDays(-30),
                EmailVerifiedAt = now.AddDays(-30)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555503"),
                FullName = "Nadia Benali (Modératrice QA)",
                Email = "moderator@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.DataModerator,
                Status = AccountStatus.Active,
                CreatedAt = now.AddDays(-20),
                EmailVerifiedAt = now.AddDays(-20)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555504"),
                FullName = "Karim Ziani (Scout)",
                Email = "scout@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.Scout,
                Status = AccountStatus.Active,
                OrganizationId = ClubPsgId,
                CreatedAt = now.AddDays(-15),
                EmailVerifiedAt = now.AddDays(-15)
            }, new[] { ClubOmId }),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555505"),
                FullName = "Thomas Laurent (Manager)",
                Email = "manager@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.Manager,
                Status = AccountStatus.Active,
                OrganizationId = ClubMonacoId,
                CreatedAt = now.AddDays(-12),
                EmailVerifiedAt = now.AddDays(-12)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555506"),
                FullName = "Sophie Bernard (Analyste Vidéo)",
                Email = "analyst@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.VideoAnalyst,
                Status = AccountStatus.Active,
                OrganizationId = ClubArsenalId,
                CreatedAt = now.AddDays(-10),
                EmailVerifiedAt = now.AddDays(-10)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555507"),
                FullName = "Lucas Moreau (Joueur)",
                Email = "player@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.Player,
                Status = AccountStatus.Active,
                OrganizationId = ClubPsgId,
                LinkedPlayerId = DemoPlayerId,
                CreatedAt = now.AddDays(-8),
                EmailVerifiedAt = now.AddDays(-8)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555508"),
                FullName = "Marc Lefèvre (En attente)",
                Email = "pending@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.Scout,
                Status = AccountStatus.PendingValidation,
                OrganizationId = ClubLyonId,
                CreatedAt = now.AddDays(-2)
            }, Array.Empty<Guid>()),
            (new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555509"),
                FullName = "Compte Suspendu Test",
                Email = "suspended@careermanager.local",
                PasswordHash = defaultDemoHash,
                Role = UserRole.Player,
                Status = AccountStatus.Suspended,
                OrganizationId = ClubAsseId,
                CreatedAt = now.AddDays(-25),
                EmailVerifiedAt = now.AddDays(-25)
            }, Array.Empty<Guid>())
        };

        foreach (var (user, extraClubs) in demoUsers)
        {
            if (await _users.EmailExistsAsync(user.Email, ct)) continue;
            await _users.AddAsync(user, ct);
            foreach (var extraClubId in extraClubs)
            {
                await _users.AssignClubAsync(user.Id, extraClubId, isPrimary: false, ct);
            }
        }
    }
}
