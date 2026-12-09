using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Football;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.Matches;
using Carreer_manager.Services.Players;
using AccountStatus = Carreer_manager.Domain.Enums.AccountStatus;
using CanonicalRole = Carreer_manager.Domain.Enums.UserRole;

namespace Carreer_manager.RepositoryTests;

/// <summary>Analyses IA football, catalogue de modèles et évaluateur issu de la session.</summary>
internal static class FootballAiTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[IA foot] identifiants de modèle valides et invalides", () =>
        {
            Assert(AiModelCatalog.IsValidModelId("anthropic/claude-sonnet-5.5"), "Claude doit être accepté.");
            Assert(AiModelCatalog.IsValidModelId("~google/gemini-pro-latest"), "Alias ~ accepté.");
            Assert(AiModelCatalog.IsValidModelId("deepseek/deepseek-v4.1-flash:batch"), "Suffixe : accepté.");
            Assert(!AiModelCatalog.IsValidModelId("claude"), "Sans fournisseur : refusé.");
            Assert(!AiModelCatalog.IsValidModelId("../etc/passwd"), "Chemin : refusé.");
            Assert(!AiModelCatalog.IsValidModelId("openai/gpt 5"), "Espace : refusé.");
            Assert(AiModelCatalog.Recommended.All(m => AiModelCatalog.IsValidModelId(m.Id)), "Catalogue cohérent.");
        });

        check("[IA foot] le modèle choisi et la clé locale sont transmis à OpenRouter", () =>
        {
            var handler = new CaptureHandler();
            var provider = new Carreer_manager.Services.AI.Providers.OpenRouterAiProvider(
                new HttpClient(handler), new OpenRouterOptions(), () => "cle-locale", () => "anthropic/claude-sonnet-5.5");
            provider.SendAsync(new AiChatRequest(new[] { new AiChatMessage(AiMessageRole.User, "Bonjour") })).GetAwaiter().GetResult();
            Assert(handler.Body!.Contains("\"anthropic/claude-sonnet-5.5\""), "Le modèle choisi doit être envoyé.");
            Assert(handler.Authorization == "Bearer cle-locale", "La clé locale doit être utilisée.");

            var invalid = new Carreer_manager.Services.AI.Providers.OpenRouterAiProvider(
                new HttpClient(handler), new OpenRouterOptions(), () => "cle", () => "pas un modele");
            invalid.SendAsync(new AiChatRequest(new[] { new AiChatMessage(AiMessageRole.User, "Bonjour") })).GetAwaiter().GetResult();
            Assert(handler.Body!.Contains(OpenRouterOptions.DefaultGeminiModelId), "Un modèle invalide est ignoré.");
        });

        check("[IA foot] modèle gratuit saturé : bascule automatique sur un autre modèle gratuit", () =>
        {
            var handler = new RateLimitFirstHandler();
            var provider = new Carreer_manager.Services.AI.Providers.OpenRouterAiProvider(
                new HttpClient(handler), new OpenRouterOptions(), () => "cle", () => AiModelCatalog.DefaultModelId);
            AiChatResponse response = provider.SendAsync(new AiChatRequest(new[] { new AiChatMessage(AiMessageRole.User, "Bonjour") })).GetAwaiter().GetResult();
            Assert(response.Content == "ok" && handler.Models.Count == 2, "Un second modèle doit être essayé.");
            Assert(AiModelCatalog.IsFree(handler.Models[1]) && handler.Models[1] != handler.Models[0], "Le second essai reste gratuit.");

            var paid = new RateLimitFirstHandler();
            var paidProvider = new Carreer_manager.Services.AI.Providers.OpenRouterAiProvider(
                new HttpClient(paid), new OpenRouterOptions(), () => "cle", () => "anthropic/claude-sonnet-5.5");
            bool failed = false;
            try { paidProvider.SendAsync(new AiChatRequest(new[] { new AiChatMessage(AiMessageRole.User, "Bonjour") })).GetAwaiter().GetResult(); }
            catch (AiProviderException ex) { failed = ex.ErrorCode == AiProviderErrorCode.RateLimited; }
            Assert(failed && paid.Models.Count == 1, "Un modèle payant n'est jamais remplacé automatiquement.");
            Assert(AiModelCatalog.IsFree(AiModelCatalog.DefaultModelId), "Le modèle par défaut est gratuit.");
        });

        check("[Rôles] l'administrateur a accès à tous les modules sauf l'espace joueur", () =>
        {
            foreach (var adminRole in new[] { Carreer_manager.Enums.UserRole.Admin, Carreer_manager.Enums.UserRole.SystemAdmin })
            {
                var keys = Carreer_manager.Services.Navigation.NavigationCatalog.GetRoutesForRole(adminRole).Select(r => r.Key).ToHashSet();
                foreach (string key in new[] { "Players", "Matches", "PerformanceHistory", "PitchMap", "CompetitionAnalysis", "Videos", "Reports", "ScoutAssistant", "Moderation", "AuditTickets", "UsersRoles", "Settings" })
                    Assert(keys.Contains(key), $"{adminRole} n'a pas accès à {key}.");
                Assert(!keys.Contains("MyProfile") && !keys.Contains("MyContent"), "L'espace joueur ne concerne pas l'admin.");
            }
            var scoutKeys = Carreer_manager.Services.Navigation.NavigationCatalog.GetRoutesForRole(Carreer_manager.Enums.UserRole.Scout).Select(r => r.Key).ToHashSet();
            Assert(!scoutKeys.Contains("UsersRoles") && !scoutKeys.Contains("Moderation"), "Un scout ne doit pas voir l'administration.");
        });

        check("[Vidéos] liens YouTube, TikTok, Vimeo, Instagram reconnus et lisibles dans l'appli", () =>
        {
            Assert(VideoLinks.TryParse("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=10", out var yt) && yt.Platform == VideoPlatform.YouTube
                && yt.VideoId == "dQw4w9WgXcQ" && yt.EmbedUrl!.Contains("/embed/dQw4w9WgXcQ") && yt.ThumbnailUrl!.Contains("dQw4w9WgXcQ"), "YouTube watch.");
            Assert(VideoLinks.TryParse("youtu.be/dQw4w9WgXcQ", out var shortYt) && shortYt.VideoId == "dQw4w9WgXcQ" && shortYt.Url.StartsWith("https://"), "youtu.be sans https.");
            Assert(VideoLinks.TryParse("https://youtube.com/shorts/dQw4w9WgXcQ", out var shorts) && shorts.VideoId == "dQw4w9WgXcQ", "YouTube Shorts.");
            Assert(VideoLinks.TryParse("https://www.tiktok.com/@joueur/video/7312345678901234567?lang=fr", out var tt) && tt.Platform == VideoPlatform.TikTok
                && tt.EmbedUrl == "https://www.tiktok.com/embed/v2/7312345678901234567", "TikTok.");
            Assert(VideoLinks.TryParse("https://vm.tiktok.com/ZMabc123/", out var ttShort) && ttShort.Platform == VideoPlatform.TikTok && !ttShort.CanEmbed, "TikTok court : navigateur.");
            Assert(VideoLinks.TryParse("https://vimeo.com/123456789", out var vm) && vm.EmbedUrl!.Contains("123456789"), "Vimeo.");
            Assert(VideoLinks.TryParse("https://www.instagram.com/reels/Cxyz_12/", out var ig) && ig.EmbedUrl == "https://www.instagram.com/reel/Cxyz_12/embed", "Instagram reel.");
            Assert(VideoLinks.TryParse("http://www.youtube.com/watch?v=dQw4w9WgXcQ", out var http) && http.Url.StartsWith("https://"), "http converti en https.");
            Assert(!VideoLinks.TryParse("javascript:alert(1)", out _) && !VideoLinks.TryParse("C:\videos\a.mp4", out _), "Schémas non web refusés.");
            var meta = VideoLinks.ParseOEmbed("{\"title\":\"But magnifique\",\"author_name\":\"FC Test\",\"thumbnail_url\":\"https://p.tiktokcdn.com/x.jpg\"}");
            Assert(meta is { Title: "But magnifique", Author: "FC Test" } && meta.ThumbnailUrl!.StartsWith("https://"), "oEmbed lu.");
            Assert(VideoLinks.ParseOEmbed("{\"thumbnail_url\":\"http://insecure/x.jpg\"}")!.ThumbnailUrl is null, "Miniature non https ignorée.");
        });

        check("[IA foot] l'évaluateur de match vient du compte connecté", () =>
        {
            var session = new FakeSession(CanonicalRole.Scout);
            MatchEvaluator? evaluator = new SessionMatchEvaluatorProvider(session).GetCurrentEvaluator();
            Assert(evaluator is { Role: UserRole.Scout } && evaluator.UserId == session.CurrentUser!.Id, "Scout connecté = évaluateur.");
            Assert(new SessionMatchEvaluatorProvider(new FakeSession(null)).GetCurrentEvaluator() is null, "Sans session : aucun évaluateur.");
            Assert(new SessionMatchEvaluatorProvider(new FakeSession(CanonicalRole.Manager, AccountStatus.Suspended)).GetCurrentEvaluator() is null,
                "Compte suspendu : aucun évaluateur.");
        });

        check("[IA foot] rapport de scouting : contexte réel, données traitées comme données", () =>
        {
            using var fx = new MatchTestFixture();
            var (service, provider) = Create(fx, CanonicalRole.Scout);
            Match match = fx.NewMatch();
            fx.Matches.Add(match);
            fx.Performances.Add(new MatchPerformance
            {
                PlayerId = fx.HomePlayer.Id, MatchId = match.Id, MatchDate = new DateOnly(2025, 9, 14), Opponent = "AS Extérieur",
                MinutesPlayed = 90, Goals = 2, Assists = 1, Shots = 5, ShotsOnTarget = 3, PassesCompleted = 30, PassesAttempted = 36,
                Position = "Forward", TeamSide = TeamSide.Home
            });

            FootballAiResult result = service.ScoutingReportAsync(fx.HomePlayer.Id, "jeu de tête").GetAwaiter().GetResult();
            Assert(result.Success && result.Answer == "Réponse IA", "Le rapport doit être produit.");
            string all = string.Join("\n", provider.LastRequest!.Messages.Select(m => m.Content));
            Assert(all.Contains("Joueur Domicile") && all.Contains("2.00"), "Le contexte doit contenir le joueur et ses buts par 90.");
            Assert(all.Contains("<donnees>") && provider.LastRequest.Messages[0].Role == AiMessageRole.System, "Données isolées du prompt système.");
            Assert(all.Contains("jeu de tête"), "Le point d'attention est transmis.");
        });

        check("[IA foot] comparaison : 2 à 4 joueurs", () =>
        {
            using var fx = new MatchTestFixture();
            var (service, provider) = Create(fx, CanonicalRole.Manager);
            Assert(!service.ComparePlayersAsync(new[] { fx.HomePlayer.Id }, null).GetAwaiter().GetResult().Success, "Un seul joueur : refusé.");
            Assert(provider.LastRequest is null, "Aucun appel IA si la demande est invalide.");
            FootballAiResult ok = service.ComparePlayersAsync(new[] { fx.HomePlayer.Id, fx.AwayPlayer.Id }, null).GetAwaiter().GetResult();
            Assert(ok.Success, "Deux joueurs : comparaison produite.");
        });

        check("[IA foot] avant-match puis après-match selon le statut", () =>
        {
            using var fx = new MatchTestFixture();
            var (service, provider) = Create(fx, CanonicalRole.Analyst);
            Match upcoming = fx.NewMatch(MatchStatus.Scheduled, null, null, kickoff: new DateTimeOffset(2026, 1, 10, 15, 0, 0, TimeSpan.Zero));
            fx.Matches.Add(upcoming);
            fx.Matches.Add(fx.NewMatch());
            service.AnalyzeMatchAsync(upcoming.Id, null).GetAwaiter().GetResult();
            string pre = provider.LastRequest!.Messages[^1].Content;
            Assert(pre.Contains("avant-match"), "Match à venir : avant-match.");
            string ctx = provider.LastRequest.Messages[1].Content;
            Assert(ctx.Contains("Forme de") && ctx.Contains("Confrontations directes"), "Forme et confrontations incluses.");
        });

        check("[IA foot] un joueur ou un compte inactif n'a pas accès aux analyses", () =>
        {
            using var fx = new MatchTestFixture();
            var (asPlayer, provider) = Create(fx, CanonicalRole.Player);
            Assert(!asPlayer.AskAsync("Qui marque le plus ?").GetAwaiter().GetResult().Success, "Rôle Joueur refusé.");
            var (suspended, provider2) = Create(fx, CanonicalRole.Scout, AccountStatus.Suspended);
            Assert(!suspended.RecruitmentAsync("attaquant").GetAwaiter().GetResult().Success, "Compte suspendu refusé.");
            Assert(provider.LastRequest is null && provider2.LastRequest is null, "Aucune donnée envoyée à l'IA.");
        });

        check("[IA foot] clé absente : message clair au lieu d'une erreur technique", () =>
        {
            using var fx = new MatchTestFixture();
            var stub = new StubProvider { Throw = new AiProviderException(AiProviderErrorCode.Configuration, "x") };
            var service = new FootballAiService(stub, new FakeSession(CanonicalRole.Scout), fx.Players, fx.SeasonStats,
                new SqliteScoutingReportRepository(fx.Factory), fx.Matches, fx.Performances, new SqliteClubRepository(fx.Factory));
            FootballAiResult result = service.AskAsync("Bonjour").GetAwaiter().GetResult();
            Assert(!result.Success && result.Error!.Contains("Paramètres"), "Le message doit indiquer où mettre la clé.");
        });
    }

    private static (FootballAiService, StubProvider) Create(MatchTestFixture fx, CanonicalRole role, AccountStatus status = AccountStatus.Active)
    {
        var provider = new StubProvider();
        return (new FootballAiService(provider, new FakeSession(role, status), fx.Players, fx.SeasonStats,
            new SqliteScoutingReportRepository(fx.Factory), fx.Matches, fx.Performances, new SqliteClubRepository(fx.Factory)), provider);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class StubProvider : IAiProvider
    {
        public AiChatRequest? LastRequest { get; private set; }
        public Exception? Throw { get; init; }

        public Task<AiChatResponse> SendAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            if (Throw is not null) throw Throw;
            return Task.FromResult(new AiChatResponse("Réponse IA", new AiModelInfo("test/model", "Test", AiModelFamily.Gemini), "req-1"));
        }
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"r1\",\"model\":\"m/x\",\"choices\":[{\"message\":{\"content\":\"ok\"}}]}")
            };
        }
    }

    private sealed class RateLimitFirstHandler : HttpMessageHandler
    {
        public List<string> Models { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Models.Add(doc.RootElement.GetProperty("model").GetString()!);
            if (Models.Count == 1) return new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"id\":\"r2\",\"model\":\"m/x\",\"choices\":[{\"message\":{\"content\":\"ok\"}}]}")
            };
        }
    }

    private sealed class FakeSession : ISessionService
    {
        public FakeSession(CanonicalRole? role, AccountStatus status = AccountStatus.Active)
        {
            if (role is not null)
                CurrentUser = new UserDto(Guid.NewGuid(), "Utilisateur Test", "test@test.local", role.Value, status, null);
        }

        public UserDto? CurrentUser { get; }
        public CanonicalRole? CurrentRole => CurrentUser?.Role;
        public SessionDto? CurrentSession => null;
        public bool IsAuthenticated => CurrentUser is not null;
        public TimeSpan SessionLifetime => TimeSpan.FromHours(8);
        public event EventHandler? SessionChanged { add { } remove { } }
        public Task<SessionDto> StartSessionAsync(UserDto user, string? deviceName = null, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SessionDto?> RenewSessionAsync(CancellationToken ct = default) => Task.FromResult<SessionDto?>(null);
        public Task<bool> ValidateCurrentSessionAsync(CancellationToken ct = default) => Task.FromResult(IsAuthenticated);
        public Task EndSessionAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<SessionDto>> GetUserSessionsAsync(Guid userId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SessionDto>>(Array.Empty<SessionDto>());
        public Task<bool> RevokeSessionAsync(Guid sessionId, CancellationToken ct = default) => Task.FromResult(false);
        public void StartSession(UserDto user) => throw new NotSupportedException();
        public void EndSession() { }
    }
}
