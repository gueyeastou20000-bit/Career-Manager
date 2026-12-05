
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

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
