using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.AI;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.AI.Orchestration;

namespace Carreer_manager.RepositoryTests;

internal static class ScoutAiTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("SearchBounded applique la limite SQL, la position et rejette les bornes invalides", () =>
        {
            using var db = new TempDatabase();
            for (int i = 0; i < 5; i++)
            {
                db.Players.Add(new Player
                {
                    FullName = $"Bounded Player {i}",
                    BirthDate = new DateOnly(2002, 1, 1),
                    PrimaryPosition = i % 2 == 0 ? "Midfielder" : "Forward",
                    Status = ValidationStatus.Verified
                });
            }

            IReadOnlyList<Player> limited = db.Players.SearchBounded(name: "Bounded Player", limit: 2);
            Assert(limited.Count == 2, $"Attendu 2 joueurs, obtenu {limited.Count}.");

            IReadOnlyList<Player> forwards = db.Players.SearchBounded(
                name: "Bounded Player",
                status: ValidationStatus.Verified,
                limit: 10,
                primaryPosition: "forward");
            Assert(forwards.Count == 2 && forwards.All(p => p.PrimaryPosition == "Forward"), "Le filtre par position/statut est incorrect.");

            AssertThrows<ArgumentOutOfRangeException>(() => db.Players.SearchBounded(limit: 0));
            AssertThrows<ArgumentOutOfRangeException>(() => db.Players.SearchBounded(limit: SqlitePlayerRepository.MaxSearchLimit + 1));
        });

        check("GetByPlayerIdBounded (rapports et stats) applique la limite SQL", () =>
        {
            using var db = new TempDatabase();
            Player player = db.SeedPlayerWithReportsAndStats(reportCount: 4, statCount: 3);

            IReadOnlyList<ScoutingReport> reports = db.Reports.GetByPlayerIdBounded(player.Id, limit: 2);
            Assert(reports.Count == 2, $"Attendu 2 rapports, obtenu {reports.Count}.");

            IReadOnlyList<PlayerSeasonStat> stats = db.Stats.GetByPlayerIdBounded(player.Id, limit: 2);
            Assert(stats.Count == 2, $"Attendu 2 stats, obtenu {stats.Count}.");

            AssertThrows<ArgumentOutOfRangeException>(() => db.Reports.GetByPlayerIdBounded(player.Id, limit: 0));
            AssertThrows<ArgumentOutOfRangeException>(() => db.Stats.GetByPlayerIdBounded(player.Id, limit: 0));
            AssertThrows<ArgumentException>(() => db.Stats.GetByPlayerIdBounded(Guid.Empty, limit: 1));
        });

        check("Propagation effective de Limit et MaxReports jusqu'aux dépôts SQL", () =>
        {
            using var db = new TempDatabase();
            var createdPlayers = new List<Player>();
            for (int i = 0; i < 5; i++)
            {
                createdPlayers.Add(db.SeedPlayerWithReportsAndStats(reportCount: 5, statCount: 1, namePrefix: "LimitTarget"));
            }

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new TestOnlySelectiveAuthorizer(createdPlayers.Select(p => p.Id).ToArray());
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            ScoutPlayerSearchResult searchResult = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(NameContains: "LimitTarget"),
                    Limit: 2)).GetAwaiter().GetResult();

            Assert(searchResult.Status == ScoutAiStatus.Success, $"Attendu Success, obtenu {searchResult.Status}.");
            Assert(searchResult.Evidence.Count <= 2 && searchResult.Evidence.Count == 2, $"Limit=2 non respectée : {searchResult.Evidence.Count} preuves.");

            ScoutReportSummaryResult reportResult = assistant.SummarizeReportsAsync(
                new ScoutReportSummaryRequest(createdPlayers[0].Id, MaxReports: 2)).GetAwaiter().GetResult();

            Assert(reportResult.Status == ScoutAiStatus.Success, $"Attendu Success, obtenu {reportResult.Status}.");
            Assert(reportResult.Evidence.Count == 2, $"MaxReports=2 non respecté : {reportResult.Evidence.Count} preuves.");
        });

        check("Limites invalides (Limit / MaxReports) rejetées avant Context Engine et LLM", () =>
        {
            using var db = new TempDatabase();
            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new FailClosedScoutResourceAuthorizer(), provider);

            foreach (int invalidLimit in new[] { 0, -3, SqlitePlayerRepository.MaxSearchLimit + 1 })
            {
                ScoutPlayerSearchResult r = assistant.SearchPlayersAsync(
                    new ScoutPlayerSearchRequest(
                        Criteria: new ScoutPlayerSearchCriteria(NameContains: "Alpha"),
                        Limit: invalidLimit)).GetAwaiter().GetResult();
                Assert(r.Status == ScoutAiStatus.InvalidRequest && provider.Calls == 0, $"Limit invalide {invalidLimit} acceptée.");
            }

            foreach (int invalidMax in new[] { 0, -1, SqliteScoutingReportRepository.MaxReportLimit + 1 })
            {
                ScoutReportSummaryResult r = assistant.SummarizeReportsAsync(
                    new ScoutReportSummaryRequest(Guid.NewGuid(), MaxReports: invalidMax)).GetAwaiter().GetResult();
                Assert(r.Status == ScoutAiStatus.InvalidRequest && provider.Calls == 0, $"MaxReports invalide {invalidMax} accepté.");
            }
        });

        check("FailClosedScoutResourceAuthorizer reste fermé par défaut", () =>
        {
            var authorizer = new FailClosedScoutResourceAuthorizer();
            var scout = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var player = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Player);
            var descriptor = new AiResourceDescriptor(PlayerId: Guid.NewGuid(), ResourceType: "Player");

            AiContextResourceDecision deniedRole = authorizer.CheckAsync(player, descriptor, Array.Empty<Guid>()).GetAwaiter().GetResult();
            Assert(deniedRole.Access == AiContextResourceAccess.Denied, "Un non-Scout doit être refusé.");

            AiContextResourceDecision deniedEmpty = authorizer.CheckAsync(scout, new AiResourceDescriptor(), Array.Empty<Guid>()).GetAwaiter().GetResult();
            Assert(deniedEmpty.Access == AiContextResourceAccess.Denied, "Un descripteur vide doit être refusé.");

            AiContextResourceDecision unverifiable = authorizer.CheckAsync(scout, descriptor, Array.Empty<Guid>()).GetAwaiter().GetResult();
            Assert(unverifiable.Access == AiContextResourceAccess.Unverifiable, "Un périmètre sans source fiable doit être Unverifiable.");
        });

        check("ClientScoutAssistant reste fermé (Unavailable) avec FailClosedScoutResourceAuthorizer", () =>
        {
            using var db = new TempDatabase();
            Player player1 = db.SeedPlayerWithReportsAndStats(reportCount: 2, statCount: 2);
            Player player2 = db.SeedPlayerWithReportsAndStats(reportCount: 1, statCount: 1);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new FailClosedScoutResourceAuthorizer();
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            ScoutPlayerSearchResult search = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(new ScoutPlayerSearchCriteria(NameContains: "Player"))).GetAwaiter().GetResult();
            Assert(search.Status == ScoutAiStatus.Unavailable && search.Evidence.Count == 0 && provider.Calls == 0, "La recherche aurait dû être bloquée avant le LLM.");

            ScoutReportSummaryResult summary = assistant.SummarizeReportsAsync(new ScoutReportSummaryRequest(player1.Id)).GetAwaiter().GetResult();
            Assert(summary.Status == ScoutAiStatus.Unavailable && summary.Evidence.Count == 0 && provider.Calls == 0, "La synthèse aurait dû être bloquée avant le LLM.");

            ScoutPlayerComparisonResult comparison = assistant.ComparePlayersAsync(new ScoutPlayerComparisonRequest([player1.Id, player2.Id])).GetAwaiter().GetResult();
            Assert(comparison.Status == ScoutAiStatus.Unavailable && comparison.Evidence.Count == 0 && provider.Calls == 0, "La comparaison aurait dû être bloquée avant le LLM.");
        });

        check("AskAsync ignore AssistantContext.RequesterRole et suit l'identité de confiance", () =>
        {
            using var db = new TempDatabase();
            var playerIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Player);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, playerIdentity, new FailClosedScoutResourceAuthorizer(), provider);

            var forgedContext = new AssistantContext(Guid.NewGuid(), UserRole.Scout);
            AssistantResponse response = assistant.AskAsync("Chercher un attaquant", forgedContext).GetAwaiter().GetResult();
            Assert(response.Sources.Count == 0 && provider.Calls == 0, "RequesterRole falsifié a permis un appel provider.");
        });

        check("Découverte par recherche filtre les ressources non autorisées et sépare preuves et prompt", () =>
        {
            using var db = new TempDatabase();
            Player allowedPlayer = db.SeedPlayerWithReportsAndStats(reportCount: 1, statCount: 1, namePrefix: "TargetAlpha");
            Player deniedPlayer = db.SeedPlayerWithReportsAndStats(reportCount: 1, statCount: 1, namePrefix: "TargetBeta");

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var selectiveAuthorizer = new TestOnlySelectiveAuthorizer(allowedPlayer.Id);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, selectiveAuthorizer, provider);

            ScoutPlayerSearchResult result = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(NameContains: "Target"),
                    NaturalLanguagePrompt: "Résumer les profils offensifs disponibles.")).GetAwaiter().GetResult();
            Assert(result.Status == ScoutAiStatus.Success, $"Attendu Success, obtenu {result.Status} ({result.ReasonCode}).");
            Assert(result.Evidence.Count == 1 && result.Evidence[0].ResourceId == allowedPlayer.Id, "Seul le joueur autorisé doit figurer dans les preuves.");
            Assert(result.Evidence.All(e => e.ResourceId != deniedPlayer.Id), "Un joueur non autorisé a fuité dans les preuves.");

            string promptPayload = string.Join("\n", provider.LastRequest!.Messages.Select(static m => m.Content));
            Assert(!promptPayload.Contains(allowedPlayer.Id.ToString("D"), StringComparison.Ordinal), "L'identifiant technique ne doit pas être envoyé dans le prompt.");
            Assert(!promptPayload.Contains("TargetAlpha", StringComparison.Ordinal), "Le nom complet PII ne doit pas être envoyé dans le prompt.");
        });

        check("Recherche multicritère explicite sépare critères SQL et prompt naturel", () =>
        {
            using var db = new TempDatabase();
            Player matching = db.SeedPlayerWithPositionAndStatus("Midfielder", ValidationStatus.Verified, "ScoutAlpha");
            Player wrongPos = db.SeedPlayerWithPositionAndStatus("Forward", ValidationStatus.Verified, "ScoutAlpha");

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new TestOnlySelectiveAuthorizer(matching.Id, wrongPos.Id);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            // Le prompt naturel ne doit pas être injecté comme filtre LIKE sur FullName.
            ScoutPlayerSearchResult result = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(
                        NameContains: "ScoutAlpha",
                        PrimaryPosition: "Midfielder",
                        Status: ValidationStatus.Verified),
                    NaturalLanguagePrompt: "Comparer son profil technique")).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.Success, $"Attendu Success, obtenu {result.Status}.");
            Assert(result.Evidence.Count == 1 && result.Evidence[0].ResourceId == matching.Id, "Le filtrage explicite position/statut n'a pas isolé le bon joueur.");

            ScoutPlayerSearchResult invalidEmpty = assistant.SearchPlayersAsync(new ScoutPlayerSearchRequest()).GetAwaiter().GetResult();
            Assert(invalidEmpty.Status == ScoutAiStatus.InvalidRequest, "Une recherche sans critère ni prompt doit être rejetée.");
        });

        check("Comparaison : 2 joueurs sans statistiques retourne InsufficientData sans appeler le LLM", () =>
        {
            using var db = new TempDatabase();
            Player p1 = db.SeedPlayerWithReportsAndStats(reportCount: 1, statCount: 0);
            Player p2 = db.SeedPlayerWithReportsAndStats(reportCount: 1, statCount: 0);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new TestOnlySelectiveAuthorizer(p1.Id, p2.Id), provider);

            ScoutPlayerComparisonResult result = assistant.ComparePlayersAsync(
                new ScoutPlayerComparisonRequest([p1.Id, p2.Id])).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.InsufficientData && provider.Calls == 0,
                $"Attendu InsufficientData sans appel LLM, obtenu {result.Status} (Calls={provider.Calls}).");
        });

        check("Comparaison : 2 joueurs avec statistiques à 0 minute retourne InsufficientData sans appeler le LLM", () =>
        {
            using var db = new TempDatabase();
            Player p1 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 0);
            Player p2 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 0);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new TestOnlySelectiveAuthorizer(p1.Id, p2.Id), provider);

            ScoutPlayerComparisonResult result = assistant.ComparePlayersAsync(
                new ScoutPlayerComparisonRequest([p1.Id, p2.Id])).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.InsufficientData && provider.Calls == 0,
                $"Des stats à 0 minute ne doivent pas être exploitables (Status={result.Status}, Calls={provider.Calls}).");
        });

        check("Comparaison : 1 joueur avec stats et 1 joueur sans données retourne InsufficientData sans appeler le LLM", () =>
        {
            using var db = new TempDatabase();
            Player p1 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 900);
            Player p2 = db.SeedPlayerWithReportsAndStats(reportCount: 0, statCount: 0);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new TestOnlySelectiveAuthorizer(p1.Id, p2.Id), provider);

            ScoutPlayerComparisonResult result = assistant.ComparePlayersAsync(
                new ScoutPlayerComparisonRequest([p1.Id, p2.Id])).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.InsufficientData && provider.Calls == 0,
                $"Attendu InsufficientData sans appel LLM, obtenu {result.Status} (Calls={provider.Calls}).");
        });

        check("Comparaison : 2 joueurs avec statistiques exploitables et comparables réussit", () =>
        {
            using var db = new TempDatabase();
            Player p1 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 900);
            Player p2 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 720);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new TestOnlySelectiveAuthorizer(p1.Id, p2.Id), provider);

            ScoutPlayerComparisonResult result = assistant.ComparePlayersAsync(
                new ScoutPlayerComparisonRequest([p1.Id, p2.Id])).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.Success && provider.Calls == 1,
                $"Attendu Success avec 1 appel LLM, obtenu {result.Status} (Calls={provider.Calls}).");
            Assert(result.Evidence.Any(e => e.SourceType == "Player" && e.ResourceId == p1.Id)
                && result.Evidence.Any(e => e.SourceType == "Player" && e.ResourceId == p2.Id)
                && result.Evidence.Count(e => e.SourceType == "PlayerSeasonStat") == 2,
                "Les preuves des deux joueurs et de leurs stats comparables doivent être présentes.");
        });

        check("Comparaison : saisons ou compétitions non comparables retourne InsufficientData sans appeler le LLM", () =>
        {
            using var db = new TempDatabase();
            Player p1 = db.SeedPlayerWithCustomStat("2024/2025", "Ligue 1", minutesPlayed: 900);
            Player p2 = db.SeedPlayerWithCustomStat("2023/2024", "Bundesliga", minutesPlayed: 900);

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, new TestOnlySelectiveAuthorizer(p1.Id, p2.Id), provider);

            ScoutPlayerComparisonResult result = assistant.ComparePlayersAsync(
                new ScoutPlayerComparisonRequest([p1.Id, p2.Id])).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.InsufficientData && provider.Calls == 0,
                $"Des saisons/compétitions disjointes ne doivent pas être comparées (Status={result.Status}, Calls={provider.Calls}).");
        });

        check("Recherche paginée : joueur autorisé découvert après plusieurs joueurs refusés ou invérifiables", () =>
        {
            using var db = new TempDatabase();
            var deniedIds = new List<Guid>();
            for (int i = 0; i < 15; i++)
            {
                Player denied = db.SeedPlayerWithPositionAndStatus(
                    "Forward",
                    ValidationStatus.Verified,
                    namePrefix: $"PagedAlpha_{i:D2}");
                deniedIds.Add(denied.Id);
            }

            Player allowed = db.SeedPlayerWithPositionAndStatus(
                "Forward",
                ValidationStatus.Verified,
                namePrefix: "PagedZeta_Allowed");

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new TestOnlySelectiveAuthorizer(allowed.Id)
            {
                UnverifiableIds = { deniedIds[0], deniedIds[1] }
            };
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            ScoutPlayerSearchResult result = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(NameContains: "Paged"),
                    Limit: 2)).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.Success, $"Attendu Success, obtenu {result.Status} ({result.ReasonCode}).");
            Assert(result.Evidence.Count == 1 && result.Evidence[0].ResourceId == allowed.Id,
                $"Seul le joueur autorisé devait être retourné (count={result.Evidence.Count}).");
            Assert(result.Evidence.All(e => e.ResourceId is { } id && !deniedIds.Contains(id)),
                "Un joueur refusé ou invérifiable a fuité dans les preuves.");

            string promptPayload = string.Join("\n", provider.LastRequest!.Messages.Select(static m => m.Content));
            foreach (Guid deniedId in deniedIds)
            {
                Assert(!promptPayload.Contains(deniedId.ToString("D"), StringComparison.Ordinal),
                    "Un identifiant refusé a fuité dans le prompt.");
            }
            Assert(!promptPayload.Contains("PagedAlpha", StringComparison.Ordinal),
                "Un joueur refusé a fuité dans le prompt.");
        });

        check("Pagination bornée : les limites maximales de décalage et de scan ne peuvent pas être dépassées", () =>
        {
            using var db = new TempDatabase();
            AssertThrows<ArgumentOutOfRangeException>(() => db.Players.SearchBounded(limit: 10, offset: -1));
            AssertThrows<ArgumentOutOfRangeException>(() => db.Players.SearchBounded(limit: 10, offset: SqlitePlayerRepository.MaxSearchOffset + 1));

            for (int i = 0; i < ScoutAiDataProvider.MaxSearchScanCandidates + 5; i++)
            {
                db.SeedPlayerWithPositionAndStatus(
                    "Midfielder",
                    ValidationStatus.Verified,
                    namePrefix: $"CapAlpha_{i:D3}");
            }

            Player beyondCap = db.SeedPlayerWithPositionAndStatus(
                "Midfielder",
                ValidationStatus.Verified,
                namePrefix: "CapZeta_Beyond");

            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new TestOnlySelectiveAuthorizer(beyondCap.Id);
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            ScoutPlayerSearchResult result = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(NameContains: "Cap"),
                    Limit: 2)).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.NoData && provider.Calls == 0,
                $"Le plafond de scan {ScoutAiDataProvider.MaxSearchScanCandidates} aurait dû stopper la pagination (Status={result.Status}).");
        });

        check("Recherche paginée : l'annulation interrompt le traitement sans appeler le LLM", () =>
        {
            using var db = new TempDatabase();
            for (int i = 0; i < 5; i++)
            {
                db.SeedPlayerWithPositionAndStatus("Forward", ValidationStatus.Verified, namePrefix: $"CancelTarget_{i}");
            }

            using var cts = new CancellationTokenSource();
            var scoutIdentity = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var authorizer = new TestOnlySelectiveAuthorizer
            {
                OnCheck = _ => cts.Cancel()
            };
            var provider = new StubProvider();
            var assistant = CreateAssistant(db, scoutIdentity, authorizer, provider);

            ScoutPlayerSearchResult result = assistant.SearchPlayersAsync(
                new ScoutPlayerSearchRequest(
                    Criteria: new ScoutPlayerSearchCriteria(NameContains: "CancelTarget"),
                    Limit: 2),
                cts.Token).GetAwaiter().GetResult();

            Assert(result.Status == ScoutAiStatus.Cancelled && provider.Calls == 0,
                $"Attendu Cancelled sans appel LLM, obtenu {result.Status} (Calls={provider.Calls}).");
        });
    }

    private static ClientScoutAssistant CreateAssistant(
        TempDatabase db,
        UserIdentity identity,
        IAiContextResourceAuthorizer authorizer,
        IAiProvider provider)
    {
        var policy = new AiContextPolicy(
            maxItems: 50,
            maxFieldCharacters: 1000,
            maxContextCharacters: 16_000,
            allowedFields:
            [
                "PrimaryPosition", "StrongFoot", "CurrentClub", "Status",
                "TechnicalRating", "TacticalRating", "PhysicalRating", "MentalRating", "QualitativeNotes",
                "Season", "Competition", "MatchesPlayed", "MinutesPlayed", "Goals", "Assists",
                "ProgressivePasses", "PassCompletionRate", "ExpectedGoals", "DistanceKm",
                "GoalsPer90", "AssistsPer90", "ProgressivePassesPer90", "ExpectedGoalsPer90"
            ],
            allowedSensitivities: [AiContextSensitivity.Internal]);

        var dataProvider = new ScoutAiDataProvider(db.Players, db.Reports, db.Stats, authorizer);
        var engine = new AiContextEngine(
            new StubIdentityProvider(identity),
            new AiAuthorizationService(new StubIdentityProvider(identity)),
            authorizer,
            dataProvider,
            policy);

        return new ClientScoutAssistant(new AiOrchestrator(engine, provider));
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertThrows<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"Exception attendue : {typeof(TException).Name}.");
    }

    private sealed class StubIdentityProvider(UserIdentity identity) : ICurrentIdentityProvider
    {
        public Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<UserIdentity?>(identity);
    }

    private sealed class TestOnlySelectiveAuthorizer(params Guid[] allowedIds) : IAiContextResourceAuthorizer
    {
        private readonly HashSet<Guid> _allowed = [.. allowedIds];
        public HashSet<Guid> UnverifiableIds { get; } = [];
        public Action<AiResourceDescriptor>? OnCheck { get; set; }

        public Task<AiContextResourceDecision> CheckAsync(
            UserIdentity trustedIdentity,
            AiResourceDescriptor resource,
            IReadOnlyList<Guid> resourceIds,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OnCheck?.Invoke(resource);

            if (resource.ResourceType == "Player" && resource.PlayerId is null && resourceIds.Count == 0)
                return Task.FromResult(AiContextResourceDecision.Allow);

            if (resource.PlayerId is { } playerId)
            {
                if (UnverifiableIds.Contains(playerId))
                    return Task.FromResult(AiContextResourceDecision.CannotVerify);

                return Task.FromResult(_allowed.Contains(playerId) ? AiContextResourceDecision.Allow : AiContextResourceDecision.Deny);
            }

            if (resourceIds.Count > 0 && resourceIds.All(id => _allowed.Contains(id)))
                return Task.FromResult(AiContextResourceDecision.Allow);

            return Task.FromResult(AiContextResourceDecision.Deny);
        }
    }

    private sealed class StubProvider : IAiProvider
    {
        public int Calls { get; private set; }
        public AiChatRequest? LastRequest { get; private set; }

        public Task<AiChatResponse> SendAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastRequest = request;
            return Task.FromResult(new AiChatResponse(
                "Synthèse simulée basée sur le contexte autorisé.",
                new AiModelInfo("fixture-model", "fixture", AiModelFamily.Gemini),
                "req_scout_test"));
        }
    }

    private sealed class TempDatabase : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"scout_ai_test_{Guid.NewGuid():N}.db");
        private readonly DatabaseConnectionFactory _factory;
        private readonly Guid _authorId = Guid.NewGuid();

        public SqlitePlayerRepository Players { get; }
        public SqliteScoutingReportRepository Reports { get; }
        public SqlitePlayerSeasonStatRepository Stats { get; }

        public TempDatabase()
        {
            var initializer = new DatabaseInitializer(_path);
            initializer.Initialize();
            _factory = new DatabaseConnectionFactory(initializer.ConnectionString);
            Players = new SqlitePlayerRepository(_factory);
            Reports = new SqliteScoutingReportRepository(_factory);
            Stats = new SqlitePlayerSeasonStatRepository(_factory);

            using var connection = _factory.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO Users (Id, FullName, Email, Role) VALUES ($id, $name, $email, $role);";
            command.Parameters.AddWithValue("$id", _authorId.ToString("D"));
            command.Parameters.AddWithValue("$name", "Scout Author");
            command.Parameters.AddWithValue("$email", $"scout_{_authorId:N}@test.local");
            command.Parameters.AddWithValue("$role", (int)UserRole.Scout);
            command.ExecuteNonQuery();
        }

        public Player SeedPlayerWithReportsAndStats(int reportCount, int statCount, string namePrefix = "Player")
        {
            var player = new Player
            {
                FullName = $"{namePrefix} {Guid.NewGuid():N}",
                BirthDate = new DateOnly(2002, 5, 10),
                PrimaryPosition = "Forward",
                StrongFoot = "Right",
                CurrentClub = "Test FC"
            };
            Players.Add(player);

            for (int i = 0; i < reportCount; i++)
            {
                Reports.Add(new ScoutingReport
                {
                    PlayerId = player.Id,
                    AuthorId = _authorId,
                    TechnicalRating = 7,
                    TacticalRating = 8,
                    PhysicalRating = 7,
                    MentalRating = 8,
                    QualitativeNotes = $"Observation {i}"
                });
            }

            for (int i = 0; i < statCount; i++)
            {
                InsertSeasonStat(player.Id, $"202{i}/202{i + 1}", "League 1", minutesPlayed: 900);
            }

            return player;
        }

        public Player SeedPlayerWithPositionAndStatus(string position, ValidationStatus status, string namePrefix = "Player")
        {
            var player = new Player
            {
                FullName = $"{namePrefix} {Guid.NewGuid():N}",
                BirthDate = new DateOnly(2002, 5, 10),
                PrimaryPosition = position,
                StrongFoot = "Right",
                CurrentClub = "Test FC",
                Status = status
            };
            Players.Add(player);
            return player;
        }

        public Player SeedPlayerWithCustomStat(string season, string competition, int minutesPlayed)
        {
            var player = SeedPlayerWithReportsAndStats(reportCount: 0, statCount: 0);
            InsertSeasonStat(player.Id, season, competition, minutesPlayed);
            return player;
        }

        private void InsertSeasonStat(Guid playerId, string season, string competition, int minutesPlayed)
        {
            using var connection = _factory.CreateOpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO PlayerSeasonStats (Id, PlayerId, Season, Competition, MatchesPlayed, MinutesPlayed, Goals, Assists, UpdatedAt)
                VALUES ($id, $playerId, $season, $comp, 10, $minutes, 5, 3, $updatedAt);
                """;
            command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$playerId", playerId.ToString("D"));
            command.Parameters.AddWithValue("$season", season);
            command.Parameters.AddWithValue("$comp", competition);
            command.Parameters.AddWithValue("$minutes", minutesPlayed);
            command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
            command.ExecuteNonQuery();
        }

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (string p in new[] { _path, _path + "-shm", _path + "-wal" })
            {
                if (File.Exists(p))
                {
                    try { File.Delete(p); } catch { }
                }
            }
        }
    }
}
