using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.AI.Orchestration;

namespace Carreer_manager.RepositoryTests;

internal static class AiOrchestratorTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        foreach (AiContextStatus status in new[]
        {
            AiContextStatus.Denied,
            AiContextStatus.InvalidRequest,
            AiContextStatus.Unavailable,
            AiContextStatus.Cancelled,
            AiContextStatus.Error
        })
        {
            AiContextStatus captured = status;
            check($"Orchestrator n’appelle pas le provider pour l’état {captured}", () =>
            {
                Fixture fixture = new(_ => ResultFor(captured));
                AiOrchestrationResult result = fixture.Run();
                Expect(result.Status, captured);
                Assert(fixture.Provider.Calls == 0, "Le provider a été appelé malgré un état de contexte non admissible.");
            });
        }

        check("NoData retourne un résultat terminal sans appeler le provider", () =>
        {
            Fixture fixture = new(_ => AiContextResult.NoData(reasonCode: "no_usable_data"));
            AiOrchestrationResult result = fixture.Run();
            Expect(result.Status, AiContextStatus.NoData);
            Assert(result.ReasonCode == "no_usable_data" && fixture.Provider.Calls == 0, "NoData n’a pas été transmis de manière terminale.");
        });

        check("Success mappe l’opération et ne transmet que les données autorisées projetées", () =>
        {
            Fixture fixture = new(_ => AiContextResult.Success(
            [
                new AiContextSection(
                    "player_summary",
                    new Dictionary<string, string?> { ["Position"] = "Forward" },
                    new AiContextSource("INTERNAL_PROVENANCE_SECRET", Guid.NewGuid()),
                    AiContextSensitivity.Internal)
            ]));
            AiOrchestrationResult result = fixture.Run(AiOrchestrationOperation.PlayerSearch);
            Expect(result.Status, AiContextStatus.Success);
            Assert(fixture.Context.LastRequest?.Permission == AiPermission.SearchPlayers, "Permission serveur incorrecte.");
            AiChatRequest? lastRequest = fixture.Provider.LastRequest;
            Assert(fixture.Provider.Calls == 1 && lastRequest is not null, "Le provider n’a pas été appelé exactement une fois.");
            if (lastRequest is null)
                throw new InvalidOperationException("La requête provider attendue est absente.");
            string payload = string.Join("\n", lastRequest.Messages.Select(static message => message.Content));
            Assert(payload.Contains("player_summary", StringComparison.Ordinal) && payload.Contains("Position", StringComparison.Ordinal) && payload.Contains("Forward", StringComparison.Ordinal), "Données autorisées absentes du prompt.");
            Assert(!payload.Contains("INTERNAL_PROVENANCE_SECRET", StringComparison.Ordinal) && !payload.Contains("PersonalData", StringComparison.Ordinal), "Métadonnées internes transmises au provider.");
            Assert(result.Answer == "Réponse simulée" && result.ProviderRequestId == "req_123", "Réponse structurée inattendue.");
        });

        check("Opération explicite est mappée côté serveur sans rôle d’interface", () =>
        {
            Fixture fixture = new(_ => SuccessContext());
            fixture.Run(AiOrchestrationOperation.AuditLogSummary);
            Assert(fixture.Context.LastRequest?.Permission == AiPermission.ReadAuditLogSummaries, "Le mapping d’opération audit est incorrect.");
        });

        check("Opération inconnue est refusée avant le Context Engine", () =>
        {
            Fixture fixture = new(_ => SuccessContext());
            AiOrchestrationResult result = fixture.Run((AiOrchestrationOperation)999);
            Expect(result.Status, AiContextStatus.InvalidRequest);
            Assert(fixture.Context.Calls == 0 && fixture.Provider.Calls == 0, "Une opération inconnue a atteint une dépendance.");
        });

        check("Annulation avant pipeline n’appelle aucune dépendance", () =>
        {
            Fixture fixture = new(_ => SuccessContext());
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            AiOrchestrationResult result = fixture.Run(token: cancellation.Token);
            Expect(result.Status, AiContextStatus.Cancelled);
            Assert(fixture.Context.Calls == 0 && fixture.Provider.Calls == 0, "Une dépendance a été appelée après annulation.");
        });

        check("Annulation pendant l’appel provider retourne Cancelled sans texte provider", () =>
        {
            using var cancellation = new CancellationTokenSource();
            Fixture fixture = new(_ => SuccessContext(), onProviderCall: _ => cancellation.Cancel());
            fixture.Provider.ThrowOnSend = token => new OperationCanceledException(token);
            AiOrchestrationResult result = fixture.Run(token: cancellation.Token);
            Expect(result.Status, AiContextStatus.Cancelled);
            Assert(result.Answer is null && fixture.Context.Calls == 1 && fixture.Provider.Calls == 1, "Le résultat d’annulation est incorrect.");
        });

        check("Annulation de l’appel est reconnue même si l’exception porte un autre token", () =>
        {
            using var cancellation = new CancellationTokenSource();
            Fixture fixture = new(_ => SuccessContext(), onProviderCall: _ => cancellation.Cancel());
            fixture.Provider.ThrowOnSend = _ => new OperationCanceledException();
            AiOrchestrationResult result = fixture.Run(token: cancellation.Token);
            Expect(result.Status, AiContextStatus.Cancelled);
            Assert(result.Answer is null && fixture.Provider.Calls == 1, "L’annulation avec token d’exception différent n’a pas été reconnue.");
        });

        check("Erreur typée provider ne divulgue ni exception ni diagnostic", () =>
        {
            Fixture fixture = new(_ => SuccessContext());
            fixture.Provider.ThrowOnSend = _ => new AiProviderException(AiProviderErrorCode.AuthenticationFailed, "secret_api_key_raw_detail");
            AiOrchestrationResult result = fixture.Run();
            Expect(result.Status, AiContextStatus.Unavailable);
            Assert(result.ReasonCode == "provider_unavailable" && result.Answer is null, "Erreur provider mal normalisée.");
            Assert(!result.ReasonCode.Contains("secret", StringComparison.Ordinal), "Un détail provider a été exposé.");
        });

        check("Exception imprévue est convertie en erreur non sensible", () =>
        {
            Fixture fixture = new(_ => throw new InvalidOperationException("secret_context_diagnostic"));
            AiOrchestrationResult result = fixture.Run();
            Expect(result.Status, AiContextStatus.Error);
            Assert(result.ReasonCode == "orchestration_error" && result.Answer is null && fixture.Provider.Calls == 0, "Erreur interne exposée ou provider appelé.");
        });

        check("CorrelationId vide est rejeté avant le Context Engine", () =>
        {
            Fixture fixture = new(_ => SuccessContext());
            AiOrchestrationResult result = fixture.Run(correlationId: Guid.Empty);
            Expect(result.Status, AiContextStatus.InvalidRequest);
            Assert(result.CorrelationId is null && fixture.Context.Calls == 0, "CorrelationId invalide transmis.");
        });
    }

    private static AiContextResult ResultFor(AiContextStatus status) => status switch
    {
        AiContextStatus.Denied => AiContextResult.Denied(),
        AiContextStatus.InvalidRequest => AiContextResult.InvalidRequest(),
        AiContextStatus.Unavailable => AiContextResult.Unavailable(),
        AiContextStatus.Cancelled => AiContextResult.Cancelled(),
        AiContextStatus.Error => AiContextResult.Error(),
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    private static AiContextResult SuccessContext() => AiContextResult.Success(
    [new AiContextSection("player_summary", new Dictionary<string, string?> { ["Name"] = "Example" }, new AiContextSource("test"), AiContextSensitivity.Internal)]);

    private static void Expect(AiContextStatus actual, AiContextStatus expected)
    {
        if (actual != expected)
            throw new InvalidOperationException($"État attendu {expected}; obtenu {actual}.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class Fixture
    {
        public StubContext Context { get; }
        public StubProvider Provider { get; } = new();
        private readonly IAiOrchestrator _orchestrator;

        public Fixture(Func<AiContextRequest?, AiContextResult> result, Action<CancellationToken>? onProviderCall = null)
        {
            Context = new StubContext(result);
            Provider.OnSend = onProviderCall;
            _orchestrator = new AiOrchestrator(Context, Provider);
        }

        public AiOrchestrationResult Run(
            AiOrchestrationOperation operation = AiOrchestrationOperation.PlayerSearch,
            CancellationToken token = default,
            Guid? correlationId = null)
        {
            var request = new AiOrchestrationRequest(
                operation,
                new AiResourceDescriptor(PlayerId: Guid.NewGuid()),
                null,
                "Summarise this authorized context",
                correlationId);
            return _orchestrator.ExecuteAsync(request, token).GetAwaiter().GetResult();
        }
    }

    private sealed class StubContext(Func<AiContextRequest?, AiContextResult> resultFactory) : IAiContextEngine
    {
        public int Calls { get; private set; }
        public AiContextRequest? LastRequest { get; private set; }

        public Task<AiContextResult> BuildAsync(AiContextRequest? request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastRequest = request;
            return Task.FromResult(resultFactory(request));
        }
    }

    private sealed class StubProvider : IAiProvider
    {
        public int Calls { get; private set; }
        public AiChatRequest? LastRequest { get; private set; }
        public Action<CancellationToken>? OnSend { get; set; }
        public Func<CancellationToken, Exception>? ThrowOnSend { get; set; }

        public Task<AiChatResponse> SendAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastRequest = request;
            OnSend?.Invoke(cancellationToken);
            if (ThrowOnSend is not null)
                throw ThrowOnSend(cancellationToken);
            return Task.FromResult(new AiChatResponse(
                "Réponse simulée",
                new AiModelInfo("fixture-model", "fixture", AiModelFamily.Gemini),
                "req_123"));
        }
    }
}
