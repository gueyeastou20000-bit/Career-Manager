using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Settings;

/// <summary>
/// SOLUTION PROVISOIRE : tant qu'il n'y a pas de connexion, tous les paramètres
/// sont rattachés à un utilisateur local unique, créé au besoin dans la table Users.
/// À remplacer par l'authentification réelle.
/// </summary>
public sealed class LocalUserService : ICurrentUserService
{
    private static readonly Guid LocalUserId =
        Guid.Parse("00000000-0000-0000-0000-000000000001");

    private readonly DatabaseConnectionFactory _factory;

    public LocalUserService(DatabaseConnectionFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    public Guid CurrentUserId => LocalUserId;

    /// <summary>À appeler APRÈS Database.Initialize() (la table Users doit exister).</summary>
    public void EnsureExists()
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT OR IGNORE INTO Users (Id, FullName, Email, Role, IsActive)
VALUES ($id, 'Utilisateur local', 'local@careermanager.local', 0, 1);";
        command.Parameters.AddWithValue("$id", LocalUserId.ToString());
        command.ExecuteNonQuery();
    }

    /// <summary>Lit les informations de l'utilisateur courant.</summary>
    public User GetCurrentUser()
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT FullName, Email, Role, IsActive FROM Users WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", LocalUserId.ToString());

        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("Utilisateur local introuvable.");

        return new User
        {
            Id = LocalUserId,
            FullName = reader.GetString(0),
            Email = reader.GetString(1),
            Role = reader.GetInt32(2) switch
            {
                0 => UserRole.Scout,
                1 => UserRole.VideoAnalyst,
                2 => UserRole.Manager,
                3 => UserRole.Player,
                4 => UserRole.DataModerator,
                5 => UserRole.SystemAdmin,
                _ => throw new InvalidOperationException("Rôle local inconnu.")
            },
            IsActive = reader.GetInt32(3) == 1
        };
    }

    /// <summary>Modifie uniquement le nom complet (information non sensible).</summary>
    public void UpdateFullName(string fullName)
    {
        fullName = (fullName ?? string.Empty).Trim();

        if (fullName.Length < 2 || fullName.Length > 80)
            throw new ArgumentException("Le nom doit contenir entre 2 et 80 caractères.");

        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Users SET FullName = $name WHERE Id = $id;";
        command.Parameters.AddWithValue("$name", fullName);
        command.Parameters.AddWithValue("$id", LocalUserId.ToString());
        command.ExecuteNonQuery();
    }
}
