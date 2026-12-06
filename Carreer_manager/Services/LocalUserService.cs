using Carreer_manager.Data;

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
}