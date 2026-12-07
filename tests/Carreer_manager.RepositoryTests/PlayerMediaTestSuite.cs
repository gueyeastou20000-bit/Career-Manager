using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Data;
using Carreer_manager.Data.Migrations;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Players;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.RepositoryTests;

internal static class PlayerMediaTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[Player/media] migration v5 additive et réexécutable", () =>
        {
            using var env = new Fixture();
            env.Database.Initialize();
            True(Convert.ToInt32(env.Scalar("PRAGMA user_version")) == 6, "Version 6 non appliquée.");
            True(Convert.ToInt64(env.Scalar("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='PlayerMedia'")) == 1, "Table média absente.");
        });

        check("[Player] Manager limité aux clubs UserClubs et rôles non déclarés refusés", () =>
        {
            using var env = new Fixture();
            var manager = env.CreateLoggedInUser(UserRole.Manager);
            var allowedClub = env.CreateClub("Allowed");
            var otherClub = env.CreateClub("Other");
            env.AssignClub(manager.Id, allowedClub);
            var allowedPlayer = env.CreatePlayer("Allowed Player", allowedClub);
            var hiddenPlayer = env.CreatePlayer("Hidden Player", otherClub);
            var access = env.Access();
            var results = access.SearchAccessiblePlayers();
            True(results.Count == 1 && results[0].Id == allowedPlayer.Id, "Le Manager a reçu des joueurs hors périmètre.");
            bool hiddenDenied = false;
            try { _ = access.GetAccessiblePlayer(hiddenPlayer.Id); } catch (UnauthorizedAccessException) { hiddenDenied = true; }
            True(hiddenDenied, "Accès au joueur d’un club non affecté accepté.");

            env.Session.EndSession();
            _ = env.CreateLoggedInUser(UserRole.Admin);
            bool adminDenied = false;
            try { _ = env.Access().SearchAccessiblePlayers(); } catch (UnauthorizedAccessException) { adminDenied = true; }
            True(adminDenied, "Accès global admin non défini accepté.");
        });

        check("[Player] joueur limité à LinkedPlayerId et média accessible au Manager affecté", () =>
        {
            using var env = new Fixture();
            var club = env.CreateClub("Player Club");
            var own = env.CreatePlayer("Own", club);
            var other = env.CreatePlayer("Other", club);
            var user = env.CreateLoggedInUser(UserRole.Player);
            env.Execute("UPDATE Users SET LinkedPlayerId=$player WHERE Id=$user", ("$player", own.Id.ToString("D")), ("$user", user.Id.ToString("D")));
            // Réouvrir la session après mise à jour pour que l’identité persistée corresponde au compte lié.
            env.Session.EndSession();
            env.Login(user.Email);
            var access = env.Access();
            True(access.SearchAccessiblePlayers().Single().Id == own.Id, "Player n’est pas limité à son lien.");
            bool otherDenied = false;
            try { _ = access.GetAccessiblePlayer(other.Id); } catch (UnauthorizedAccessException) { otherDenied = true; }
            True(otherDenied, "Player a consulté un autre profil.");

            env.Session.EndSession();
            var manager = env.CreateLoggedInUser(UserRole.Manager);
            env.AssignClub(manager.Id, club);
            var mediaService = env.MediaService();
            string photo = Path.Combine(Path.GetTempPath(), $"cm_media_{Guid.NewGuid():N}.jpg");
            File.WriteAllBytes(photo, new byte[] { 1, 2, 3 });
            try
            {
                var entry = mediaService.AddReference(own.Id, photo, PlayerMediaType.Photo, "Test photo");
                True(entry.FileExists && mediaService.GetForPlayer(own.Id).Count == 1, "Référence média non persistée.");
                True(mediaService.RemoveReference(entry.Media.Id), "Référence média non retirée.");
                True(File.Exists(photo), "Le retrait a supprimé le fichier source.");
                var missingReference = mediaService.AddReference(own.Id, photo, PlayerMediaType.Photo, "Fichier déplacé après ajout");
                File.Delete(photo);
                var missingEntry = mediaService.GetForPlayer(own.Id).Single();
                True(!missingEntry.FileExists, "Le fichier disparu n’est pas signalé.");
                True(mediaService.RemoveReference(missingReference.Media.Id), "Référence du fichier absent non retirable.");
            }
            finally { if (File.Exists(photo)) File.Delete(photo); }
        });

        check("[Player/media] extensions interdites et fichiers absents refusés", () =>
        {
            using var env = new Fixture();
            var policy = new PlayerMediaPathPolicy(Path.Combine(Path.GetTempPath(), $"cm_root_{Guid.NewGuid():N}"));
            bool badExtension = false;
            try { policy.StoreExistingPath(Path.Combine(Path.GetTempPath(), "file.exe"), PlayerMediaType.Photo); } catch (ArgumentException) { badExtension = true; }
            bool missing = false;
            try { policy.StoreExistingPath(Path.Combine(Path.GetTempPath(), $"missing_{Guid.NewGuid():N}.jpg"), PlayerMediaType.Photo); } catch (FileNotFoundException) { missing = true; }
            True(badExtension && missing, "Extension ou fichier absent accepté.");
        });
    }

    private static void True(bool value, string message) { if (!value) throw new Exception(message); }

    private sealed class Fixture : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"cm_player_media_{Guid.NewGuid():N}.db");
        public DatabaseInitializer Database { get; }
        public DatabaseConnectionFactory Factory { get; }
        public UserRepository Users { get; }
        public SessionRepository Sessions { get; }
        public SessionService Session { get; }
        private readonly AuthService _auth;
        private readonly IPlayerRepository _players;
        private readonly SqlitePlayerMediaRepository _media;
        public Fixture()
        {
            Database = new DatabaseInitializer(_path); Database.Initialize();
            Factory = new DatabaseConnectionFactory(Database.ConnectionString);
            Users = new UserRepository(Factory); Sessions = new SessionRepository(Factory);
            Session = new SessionService(Sessions, Users); _auth = new AuthService(Users, new BcryptPasswordHasher(), Session);
            _players = new SqlitePlayerRepository(Factory); _media = new SqlitePlayerMediaRepository(Factory);
        }
        public object? Scalar(string sql) { using var c = Factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; return cmd.ExecuteScalar(); }
        public void Execute(string sql, params (string Name, object Value)[] args) { using var c = Factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; foreach (var a in args) cmd.Parameters.AddWithValue(a.Name, a.Value); cmd.ExecuteNonQuery(); }
        public User CreateLoggedInUser(UserRole role) { var u = new User { FullName = "Test " + role, Email = $"{role}_{Guid.NewGuid():N}@test.local", PasswordHash = new BcryptPasswordHasher().Hash("Password123"), Role = role, Status = AccountStatus.Active, EmailVerifiedAt = DateTimeOffset.UtcNow }; Users.AddAsync(u).GetAwaiter().GetResult(); Login(u.Email); return u; }
        public void Login(string email) { var result = _auth.LoginAsync(email, "Password123").GetAwaiter().GetResult(); if (!result.Success) throw new Exception("Connexion de fixture refusée : " + result.ErrorCode); }
        public Guid CreateClub(string name) { var id = Guid.NewGuid(); Execute("INSERT INTO Clubs(Id,Name) VALUES($id,$name)", ("$id", id.ToString("D")), ("$name", name)); return id; }
        public void AssignClub(Guid userId, Guid clubId) => Execute("INSERT INTO UserClubs(UserId,ClubId,IsPrimary,AssignedAt) VALUES($u,$c,1,$at)", ("$u", userId.ToString("D")), ("$c", clubId.ToString("D")), ("$at", DateTimeOffset.UtcNow.ToString("O")));
        public Player CreatePlayer(string name, Guid clubId) { var p = new Player { FullName = name, BirthDate = new DateOnly(2000, 1, 1), PrimaryPosition = "Forward", ClubId = clubId }; _players.Add(p); return p; }
        public PlayerAccessService Access() => new(Session, Users, _players);
        public PlayerMediaService MediaService() => new(_media, Access(), new PlayerMediaPathPolicy(Path.Combine(Path.GetTempPath(), $"cm_media_root_{Guid.NewGuid():N}")));
        public void Dispose() { SqliteConnection.ClearAllPools(); foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" }) if (File.Exists(f)) File.Delete(f); }
    }
}
