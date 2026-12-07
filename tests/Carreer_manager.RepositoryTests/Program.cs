
using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Development;
using DomainUserRole = Carreer_manager.Domain.Enums.UserRole;
using LegacyUserRole = Carreer_manager.Enums.UserRole;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.RepositoryTests;
using Microsoft.Data.Sqlite;

if (args.Length > 0 && args[0] == "--seed-demo-db")
{
    string targetDb = "demo-data/career_manager_demo_20261207.db";
    string repoRoot = ".";
    for (int i = 1; i < args.Length - 1; i++)
    {
        if (args[i] == "--database") targetDb = args[i + 1];
        if (args[i] == "--repository-root") repoRoot = args[i + 1];
    }
    targetDb = Path.GetFullPath(targetDb);
    repoRoot = Path.GetFullPath(repoRoot);

    Console.WriteLine("=== EXECUTION SEED DEMO ===");
    Console.WriteLine($"Base cible : {targetDb}");
    Console.WriteLine($"Racine : {repoRoot}");

    string? parentDir = Path.GetDirectoryName(targetDb);
    if (!string.IsNullOrWhiteSpace(parentDir)) Directory.CreateDirectory(parentDir);

    if (File.Exists(targetDb))
    {
        string backup = targetDb + ".bak_" + DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss");
        File.Copy(targetDb, backup, overwrite: true);
        Console.WriteLine($"Sauvegarde pré-seed créée : {backup}");
    }

    var dbInitializer = new DatabaseInitializer(targetDb);
    dbInitializer.Initialize();
    var factory = dbInitializer.ConnectionFactory;

    // 1. Seed demo accounts
    var demoAccountRunner = new DemoAccountSeedRunner();
    var accountReport = demoAccountRunner.RunAsync("Elcholo2026", dbInitializer).GetAwaiter().GetResult();
    Console.WriteLine($"Seed comptes démo : {accountReport.Created} créés, {accountReport.AlreadyPresent} conservés.");

    // 2. Ensure elcholo account exists with Manager role & active status
    var hasher = new BcryptPasswordHasher();
    string elcholoId;
    using (var conn = factory.CreateOpenConnection())
    {
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT Id FROM Users WHERE Email='elcholo@test.local' OR FullName='elcholo' LIMIT 1;";
        object? existingId = checkCmd.ExecuteScalar();
        if (existingId is string idStr)
        {
            elcholoId = idStr;
            using var updateCmd = conn.CreateCommand();
            updateCmd.CommandText = "UPDATE Users SET PasswordHash=$h, Role=3, M3Role=3, Status=1, IsActive=1 WHERE Id=$id;";
            updateCmd.Parameters.AddWithValue("$h", hasher.Hash("Elcholo2026"));
            updateCmd.Parameters.AddWithValue("$id", elcholoId);
            updateCmd.ExecuteNonQuery();
            Console.WriteLine($"Compte elcholo mis à jour (Id={elcholoId}).");
        }
        else
        {
            elcholoId = Guid.NewGuid().ToString("D");
            using var insertCmd = conn.CreateCommand();
            insertCmd.CommandText = @"INSERT INTO Users (Id, FullName, Email, PasswordHash, Role, M3Role, Status, IsActive, CreatedAt)
                VALUES ($id, 'elcholo', 'elcholo@test.local', $h, 3, 3, 1, 1, $at);";
            insertCmd.Parameters.AddWithValue("$id", elcholoId);
            insertCmd.Parameters.AddWithValue("$h", hasher.Hash("Elcholo2026"));
            insertCmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
            insertCmd.ExecuteNonQuery();
            Console.WriteLine($"Compte elcholo créé (Id={elcholoId}).");
        }
    }

    // 3. Seed Premier League
    var leagues = new SqliteLeagueRepository(factory);
    var clubs = new SqliteClubRepository(factory);
    var competitions = new SqliteCompetitionRepository(factory);
    var players = new SqlitePlayerRepository(factory);
    var plRunner = new PremierLeagueDemoSeedRunner(factory, leagues, clubs, competitions, players);
    PremierLeagueDemoSeedReport plReport = plRunner.Run(repoRoot);
    Console.WriteLine($"Seed Premier League : Ligue={plReport.LeagueCreated}, Compétition={plReport.CompetitionCreated}, Clubs={plReport.ClubsCreated}, Joueurs={plReport.PlayersCreated}, Joueurs conservés={plReport.PlayersPreserved}");

    // 4. Assign UserClubs for elcholo & manager@career-manager.test
    Club? arsenal = clubs.FindByName("Arsenal");
    if (arsenal is not null)
    {
        var usersRepo = new UserRepository(factory);
        var demoClubs = new[] { "Arsenal", "Chelsea", "Liverpool", "Manchester City", "Newcastle United", "Aston Villa", "Manchester United", "Tottenham Hotspur" };
        var demoClubIds = demoClubs.Select(name => clubs.FindByName(name)?.Id).OfType<Guid>().ToArray();

        User? managerUser = usersRepo.FindByEmailAsync("manager@career-manager.test").GetAwaiter().GetResult();

        foreach (string uId in new[] { elcholoId, managerUser?.Id.ToString("D") }.OfType<string>())
        {
            if (Guid.TryParse(uId, out Guid userGuid))
            {
                usersRepo.AssignClubAsync(userGuid, arsenal.Id, primary: true).GetAwaiter().GetResult();
                foreach (Guid cId in demoClubIds.Where(id => id != arsenal.Id))
                {
                    usersRepo.AssignClubAsync(userGuid, cId, primary: false).GetAwaiter().GetResult();
                }
            }
        }
        Console.WriteLine($"Associations UserClubs ajoutées pour elcholo et manager@career-manager.test (Club principal : Arsenal + 7 clubs secondaires).");
    }

    // 5. Verification Report
    Console.WriteLine("\n=== VERIFICATION SQL ===");
    using (var conn = factory.CreateOpenConnection())
    {
        static int Scalar(SqliteConnection c, string sql)
        {
            using var cmd = c.CreateCommand(); cmd.CommandText = sql; return Convert.ToInt32(cmd.ExecuteScalar());
        }
        Console.WriteLine($"Users: {Scalar(conn, "SELECT COUNT(*) FROM Users")}");
        Console.WriteLine($"Leagues: {Scalar(conn, "SELECT COUNT(*) FROM Leagues")}");
        Console.WriteLine($"Competitions: {Scalar(conn, "SELECT COUNT(*) FROM Competitions")}");
        Console.WriteLine($"Clubs: {Scalar(conn, "SELECT COUNT(*) FROM Clubs")}");
        Console.WriteLine($"CompetitionClubs: {Scalar(conn, "SELECT COUNT(*) FROM CompetitionClubs")}");
        Console.WriteLine($"Players: {Scalar(conn, "SELECT COUNT(*) FROM Players")}");
        Console.WriteLine($"UserClubs: {Scalar(conn, "SELECT COUNT(*) FROM UserClubs")}");

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT p.FullName, p.CurrentClub, c.Name, p.PhotoPath FROM Players p LEFT JOIN Clubs c ON p.ClubId = c.Id;";
        using var reader = cmd.ExecuteReader();
        Console.WriteLine("\n--- Joueurs dans la base ---");
        while (reader.Read())
        {
            Console.WriteLine($"- {reader.GetString(0)} | Club: {reader.GetString(1)} (DbClub: {reader.GetString(2)}) | Photo: {reader.GetString(3)}");
        }
    }

    Console.WriteLine("\n=== SEED TERMINE AVEC SUCCES ===");
    return;
}

string databasePath = Path.Combine(
    Path.GetTempPath(),
    $"career_manager_tests_{Guid.NewGuid():N}.db");

int passed = 0;
int failed = 0;

void Check(string name, Action test)
{
    try
    {
        test();
        passed++;
        Console.WriteLine($"[OK] {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"[ECHEC] {name}");
        Console.WriteLine($"       {ex.GetType().Name}: {ex.Message}");
    }
}

try
{
    var database = new DatabaseInitializer(databasePath);
    database.Initialize();

    var factory = new DatabaseConnectionFactory(database.ConnectionString);

    var players = new SqlitePlayerRepository(factory);
    var reports = new SqliteScoutingReportRepository(factory);
    var tickets = new SqliteDataAuditTicketRepository(factory);

    // Créer un utilisateur auteur nécessaire à la clé étrangère.
    Guid authorId = Guid.NewGuid();

    using (var connection = factory.CreateOpenConnection())
    using (var command = connection.CreateCommand())
    {
        command.CommandText = """
            INSERT INTO Users (Id, FullName, Email, Role)
            VALUES ($id, $name, $email, $role);
            """;

        command.Parameters.AddWithValue("$id", authorId.ToString());
        command.Parameters.AddWithValue("$name", "Test Author");
        command.Parameters.AddWithValue("$email", $"author_{authorId:N}@test.local");
        command.Parameters.AddWithValue("$role", (int)UserRole.Scout);

        command.ExecuteNonQuery();
    }

    // 1. Ajouter et relire un joueur.
    var player = new Player
    {
        FullName = "Test Player",
        BirthDate = new DateOnly(2002, 5, 10),
        PrimaryPosition = "Forward",
        StrongFoot = "Right",
        CurrentClub = "Test Club"
    };

    Check("Ajout et lecture d'un joueur", () =>
    {
        players.Add(player);

        var saved = players.GetById(player.Id);

        if (saved is null ||
            saved.FullName != player.FullName ||
            saved.BirthDate != player.BirthDate)
        {
            throw new Exception("Les données du joueur ne correspondent pas.");
        }
    });

    // 2. Ajouter un rapport avec des évaluations valides.
    var report = new ScoutingReport
    {
        PlayerId = player.Id,
        AuthorId = authorId,
        TechnicalRating = 10,
        TacticalRating = 8,
        PhysicalRating = 7,
        MentalRating = 9,
        QualitativeNotes = "Test de rapport"
    };

    Check("Ajout d'un rapport avec notes de 0 à 10", () =>
    {
        reports.Add(report);

        var saved = reports.GetByPlayerId(player.Id);

        if (!saved.Any(r => r.Id == report.Id))
            throw new Exception("Le rapport n'a pas été retrouvé.");
    });

    // Consultation combinée : aucune commande d'écriture n'est exécutée par Search.
    Check("Consultation GUID, liste, nom et filtres combinés sans altérer l'historique", () =>
    {
        Guid clubId = Guid.NewGuid();
        using (var connection = factory.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO Clubs (Id, Name) VALUES ($id, $name);";
            command.Parameters.AddWithValue("$id", clubId.ToString("D"));
            command.Parameters.AddWithValue("$name", "Search Test Club");
            command.ExecuteNonQuery();

            command.Parameters.Clear();
            command.CommandText = "UPDATE Players SET ClubId = $clubId WHERE Id = $id;";
            command.Parameters.AddWithValue("$clubId", clubId.ToString("D"));
            command.Parameters.AddWithValue("$id", player.Id.ToString("D"));
            command.ExecuteNonQuery();

            command.Parameters.Clear();
            command.CommandText = """
                INSERT INTO PlayerSeasonStats (
                    Id, PlayerId, Season, Competition, UpdatedAt)
                VALUES ($id, $playerId, $season, $competition, $updatedAt);
                """;
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$playerId", player.Id.ToString("D"));
            command.Parameters.AddWithValue("$season", "2025/2026");
            command.Parameters.AddWithValue("$competition", "Test League");
            command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
            command.ExecuteNonQuery();

            command.Parameters.Clear();
            command.CommandText = """
                INSERT INTO MatchPerformances (Id, PlayerId, MatchDate, Opponent)
                VALUES ($id, $playerId, $matchDate, $opponent);
                """;
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$playerId", player.Id.ToString("D"));
            command.Parameters.AddWithValue("$matchDate", "2025-10-15");
            command.Parameters.AddWithValue("$opponent", "Historical Test Opponent");
            command.ExecuteNonQuery();
        }

        var specialCharacterPlayer = new Player
        {
            FullName = "Special 100%_\\Target",
            BirthDate = new DateOnly(2001, 2, 3),
            PrimaryPosition = "Forward"
        };
        players.Add(specialCharacterPlayer);

        var unicodePlayer = new Player
        {
            FullName = "Émile Unicode",
            BirthDate = new DateOnly(2000, 4, 5),
            PrimaryPosition = "Midfielder"
        };
        players.Add(unicodePlayer);

        var before = players.GetById(player.Id)
            ?? throw new Exception("Le joueur préparé est introuvable.");
        int reportCountBefore = reports.GetByPlayerId(player.Id).Count;
        int statsCountBefore;
        int matchCountBefore;
        using (var connection = factory.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM PlayerSeasonStats WHERE PlayerId = $id;";
            command.Parameters.AddWithValue("$id", player.Id.ToString("D"));
            statsCountBefore = Convert.ToInt32(command.ExecuteScalar());

            command.CommandText = "SELECT COUNT(*) FROM MatchPerformances WHERE PlayerId = $id;";
            matchCountBefore = Convert.ToInt32(command.ExecuteScalar());
        }

        var byId = players.GetById(player.Id);
        if (byId is null || byId.Id != player.Id ||
            byId.DisplayName != $"{byId.FullName} ({player.Id:D})")
            throw new Exception("La consultation GUID ou le libellé nom+GUID est incorrect.");

        if (!players.GetAll().Any(p => p.Id == player.Id))
            throw new Exception("La liste complète n'inclut pas le joueur.");

        if (!players.Search(name: "test pla").Any(p => p.Id == player.Id))
            throw new Exception("La recherche partielle par nom est incorrecte.");

        if (!players.Search(clubId: clubId).Any(p => p.Id == player.Id))
            throw new Exception("Le filtre par club est incorrect.");

        if (!players.Search(status: ValidationStatus.PendingVerification).Any(p => p.Id == player.Id))
            throw new Exception("Le filtre par statut est incorrect.");

        var combined = players.Search("TEST PLA", clubId, ValidationStatus.PendingVerification);
        if (combined.Count != 1 || combined[0].Id != player.Id)
            throw new Exception("La combinaison des filtres n'est pas correcte.");

        foreach (string literal in new[] { "%", "_", "\\" })
        {
            var literalMatches = players.Search(name: literal);
            if (literalMatches.Count != 1 || literalMatches[0].Id != specialCharacterPlayer.Id)
                throw new Exception($"Le caractère LIKE {literal} n'a pas été traité littéralement.");
        }

        int allPlayersCount = players.GetAll().Count;
        if (players.Search(name: string.Empty).Count != allPlayersCount ||
            players.Search(name: "   ").Count != allPlayersCount)
            throw new Exception("Un nom vide ou composé d'espaces aurait dû ignorer le filtre nom.");

        if (players.Search(name: "émile").Any(p => p.Id == unicodePlayer.Id))
            throw new Exception("Le comportement SQLite LIKE Unicode ne correspond pas à sa portée documentée.");

        var after = players.GetById(player.Id)
            ?? throw new Exception("Le joueur a disparu après les consultations.");
        if (after.Id != before.Id || after.ClubId != before.ClubId ||
            after.Status != before.Status || after.FullName != before.FullName)
            throw new Exception("Une recherche a modifié les données du joueur.");

        if (reports.GetByPlayerId(player.Id).Count != reportCountBefore)
            throw new Exception("Une recherche a modifié les rapports historiques.");

        using (var connection = factory.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM PlayerSeasonStats WHERE PlayerId = $id;";
            command.Parameters.AddWithValue("$id", player.Id.ToString("D"));
            if (Convert.ToInt32(command.ExecuteScalar()) != statsCountBefore)
                throw new Exception("Une recherche a modifié les statistiques historiques.");

            command.CommandText = "SELECT COUNT(*) FROM MatchPerformances WHERE PlayerId = $id;";
            if (Convert.ToInt32(command.ExecuteScalar()) != matchCountBefore)
                throw new Exception("Une recherche a modifié les performances de match historiques.");
        }
    });

    Check("Rejet des filtres avec GUID de club ou statut invalides", () =>
    {
        bool rejectedClub = false;
        try
        {
            players.Search(clubId: Guid.Empty);
        }
        catch (ArgumentException)
        {
            rejectedClub = true;
        }

        bool rejectedStatus = false;
        try
        {
            players.Search(status: (ValidationStatus)999);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedStatus = true;
        }

        if (!rejectedClub || !rejectedStatus)
            throw new Exception("Un filtre invalide a été accepté.");
    });

    // 3. Refuser une note supérieure à 10.
    Check("Rejet d'une note supérieure à 10", () =>
    {
        var invalidReport = new ScoutingReport
        {
            PlayerId = player.Id,
            AuthorId = authorId,
            TechnicalRating = 11,
            TacticalRating = 8,
            PhysicalRating = 7,
            MentalRating = 9
        };

        bool rejected = false;

        try
        {
            reports.Add(invalidReport);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejected = true;
        }

        if (!rejected)
            throw new Exception("La note 11 a été acceptée.");
    });

    // 4. Ajouter puis modifier un ticket d'audit.
    var ticket = new DataAuditTicket
    {
        TargetEntity = "Player",
        TargetId = player.Id,
        AnomalyDescription = "Test anomaly",
        Status = TicketStatus.Open
    };

    Check("Ajout et mise à jour d'un ticket d'audit", () =>
    {
        tickets.Add(ticket);

        ticket.Status = TicketStatus.InReview;
        tickets.Update(ticket);

        var saved = tickets.GetById(ticket.Id);

        if (saved is null || saved.Status != TicketStatus.InReview)
            throw new Exception("La mise à jour du ticket a échoué.");
    });

    // 5. Vérifier le rejet d'un auteur inexistant.
    Check("Clé étrangère du rapport vers Users", () =>
    {
        var invalidReport = new ScoutingReport
        {
            PlayerId = player.Id,
            AuthorId = Guid.NewGuid(),
            TechnicalRating = 5,
            TacticalRating = 5,
            PhysicalRating = 5,
            MentalRating = 5
        };

        bool rejected = false;

        try
        {
            reports.Add(invalidReport);
        }
        catch (SqliteException)
        {
            rejected = true;
        }

        if (!rejected)
            throw new Exception("Un auteur inexistant a été accepté.");
    });

    // 6. Vérifier le rejet d'un joueur inexistant dans un rapport.
    Check("Clé étrangère du rapport vers Players", () =>
    {
        var invalidReport = new ScoutingReport
        {
            PlayerId = Guid.NewGuid(),
            AuthorId = authorId,
            TechnicalRating = 5,
            TacticalRating = 5,
            PhysicalRating = 5,
            MentalRating = 5
        };

        bool rejected = false;

        try
        {
            reports.Add(invalidReport);
        }
        catch (SqliteException)
        {
            rejected = true;
        }

        if (!rejected)
            throw new Exception("Un joueur inexistant a été accepté.");
    });



    // 7. Vérifier les limites autorisées : 0 et 10.
    Check("Acceptation des notes minimales et maximales", () =>
    {
        var minimumReport = new ScoutingReport
        {
            PlayerId = player.Id,
            AuthorId = authorId,
            TechnicalRating = 0,
            TacticalRating = 0,
            PhysicalRating = 0,
            MentalRating = 0
        };

        var maximumReport = new ScoutingReport
        {
            PlayerId = player.Id,
            AuthorId = authorId,
            TechnicalRating = 10,
            TacticalRating = 10,
            PhysicalRating = 10,
            MentalRating = 10
        };

        reports.Add(minimumReport);
        reports.Add(maximumReport);

        var saved = reports.GetByPlayerId(player.Id);

        if (!saved.Any(r => r.Id == minimumReport.Id) ||
            !saved.Any(r => r.Id == maximumReport.Id))
        {
            throw new Exception("Les notes limites n'ont pas été enregistrées.");
        }
    });

    // 8. Vérifier la mise à jour d'un joueur inexistant.
    Check("Rejet de la mise à jour d'un joueur inexistant", () =>
    {
        var missingPlayer = new Player
        {
            Id = Guid.NewGuid(),
            FullName = "Unknown Player",
            BirthDate = new DateOnly(2000, 1, 1),
            PrimaryPosition = "Forward"
        };

        bool rejected = false;

        try
        {
            players.Update(missingPlayer);
        }
        catch (KeyNotFoundException)
        {
            rejected = true;
        }

        if (!rejected)
            throw new Exception("La mise à jour d'un joueur inexistant a été acceptée.");
    });

    // 9. Vérifier la clé étrangère du ticket vers Users.
    Check("Clé étrangère du ticket vers Users", () =>
    {
        var invalidTicket = new DataAuditTicket
        {
            AssignedAdminId = Guid.NewGuid(),
            TargetEntity = "Player",
            TargetId = player.Id,
            AnomalyDescription = "Invalid administrator test"
        };

        bool rejected = false;

        try
        {
            tickets.Add(invalidTicket);
        }
        catch (SqliteException)
        {
            rejected = true;
        }

        if (!rejected)
            throw new Exception("Un administrateur inexistant a été accepté.");
    });

    // 10. Vérifier la suppression en cascade des rapports.
    Check("Suppression en cascade des rapports d'un joueur", () =>
    {
        using var connection = factory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
        DELETE FROM Players
        WHERE Id = $id;
        """;

        command.Parameters.AddWithValue("$id", player.Id.ToString());

        int affectedRows = command.ExecuteNonQuery();

        if (affectedRows != 1)
            throw new Exception("Le joueur n'a pas été supprimé.");

        var remainingReports = reports.GetByPlayerId(player.Id);

        if (remainingReports.Count != 0)
            throw new Exception("Les rapports du joueur n'ont pas été supprimés.");
    });

    AiProviderTestSuite.Run(Check);
    IdentityAuthorizationTestSuite.Run(Check);
    AiContextEngineTestSuite.Run(Check);
    AiOrchestratorTestSuite.Run(Check);
    ScoutAiTestSuite.Run(Check);
    BackOfficeAdminTestSuite.Run(Check);
	    AuthSessionTestSuite.Run(Check);
		    DemoAccountSeedTestSuite.Run(Check);
		    PlayerMediaTestSuite.Run(Check);
		    PremierLeagueDemoSeedTestSuite.Run(Check);

		    // Module Match & Performance Analysis (membre 4).
    MatchPersistenceTestSuite.Run(Check);
    MatchManagementTestSuite.Run(Check);
    MatchEventTestSuite.Run(Check);
    MatchStatisticsTestSuite.Run(Check);
    PlayerRatingTestSuite.Run(Check);
    MatchAnalysisTestSuite.Run(Check);
    PerformanceHistoryTestSuite.Run(Check);
    MatchImportTestSuite.Run(Check);

    Console.WriteLine();
    Console.WriteLine($"Résultat : {passed} réussi(s), {failed} échec(s).");
}
catch (Exception ex)
{
    Console.WriteLine();
    Console.WriteLine("[ERREUR GLOBALE]");
    Console.WriteLine(ex);
    failed++;
}
finally
{
    SqliteConnection.ClearAllPools();

    foreach (string path in new[]
    {
        databasePath,
        databasePath + "-shm",
        databasePath + "-wal"
    })
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException ex)
        {
            Console.WriteLine(
                $"Attention : impossible de supprimer {path} : {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine(
                $"Attention : accès refusé pour {path} : {ex.Message}");
        }
    }
}

Environment.ExitCode = failed == 0 ? 0 : 1;
