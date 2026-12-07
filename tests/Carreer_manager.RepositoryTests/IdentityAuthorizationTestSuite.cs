using Carreer_manager.Enums;
using Carreer_manager.Services.AI;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.RepositoryTests;

internal static class IdentityAuthorizationTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("Autorisation IA refuse une identité absente", () => Denied(null, AiPermission.UseScoutAssistant, AuthorizationDenialReason.IdentityUnavailable));
        check("Autorisation IA refuse une identité non authentifiée", () => Denied(Identity(UserRole.Scout, authenticated: false), AiPermission.UseScoutAssistant, AuthorizationDenialReason.NotAuthenticated));
        check("Autorisation IA refuse un utilisateur désactivé", () => Denied(Identity(UserRole.Scout, active: false), AiPermission.UseScoutAssistant, AuthorizationDenialReason.UserInactive));
        check("Autorisation IA refuse un identifiant vide", () => Denied(new UserIdentity(Guid.Empty, true, true, UserRole.Scout), AiPermission.UseScoutAssistant, AuthorizationDenialReason.InvalidIdentity));
        check("Autorisation IA refuse un rôle inconnu", () => Denied(new UserIdentity(Guid.NewGuid(), true, true, (UserRole)999), AiPermission.UseScoutAssistant, AuthorizationDenialReason.InvalidIdentity));
        check("Identité privilégiée non authentifiée reste refusée", () => Denied(Identity(UserRole.SystemAdmin, authenticated: false), AiPermission.UseAdminAssistant, AuthorizationDenialReason.NotAuthenticated));
        check("Identité privilégiée désactivée reste refusée", () => Denied(Identity(UserRole.SystemAdmin, active: false), AiPermission.UseAdminAssistant, AuthorizationDenialReason.UserInactive));
        check("Autorisation IA refuse une permission inconnue", () => Denied(Identity(UserRole.SystemAdmin), (AiPermission)999, AuthorizationDenialReason.UnknownPermission));
        check("Permission inconnue ne résout pas l'identité", InvalidPermissionDoesNotResolveIdentity);
        check("Player ne reçoit aucune permission privée IA", PlayerDenied);
        check("Scout reçoit uniquement ses permissions Scout", ScoutPermissions);
        check("VideoAnalyst ne reçoit pas de permission Scout ou Admin", () => RoleDenied(UserRole.VideoAnalyst));
        check("Manager reçoit uniquement sa permission d’analyse", ManagerPermissions);
        check("DataModerator reçoit les permissions Admin, pas Scout", () => AdminPermissions(UserRole.DataModerator));
        check("SystemAdmin reçoit les permissions Admin, pas Scout", () => AdminPermissions(UserRole.SystemAdmin));
        check("Un refus de capacité est explicite", () => Denied(Identity(UserRole.Player), AiPermission.UseAdminAssistant, AuthorizationDenialReason.PermissionNotGranted));
        check("Le service décide depuis l'identité fournie malgré un contexte privilégié distinct", DecisionUsesProviderIdentityNotSeparatePrivilegedContext);
        check("Organisation absente reste représentable sans prétendre à l’isolation", OrganizationMayBeAbsent);
        check("Fournisseur d’identité propage l’annulation", CancellationPropagates);
        check("Fournisseur d’identité propage les erreurs", ProviderErrorPropagates);
    }

    private static UserIdentity Identity(UserRole role, bool authenticated = true, bool active = true, Guid? organizationId = null) =>
        new(Guid.NewGuid(), authenticated, active, role, organizationId);

    private static void PlayerDenied()
    {
        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
            AssertDenied(Identity(UserRole.Player), permission, AuthorizationDenialReason.PermissionNotGranted);
    }

    private static void ScoutPermissions()
    {
        AiPermission[] granted = [AiPermission.UseScoutAssistant, AiPermission.SearchPlayers, AiPermission.ComparePlayers, AiPermission.ReadScoutingReportSummaries];
        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
        {
            AuthorizationDecision decision = Decide(Identity(UserRole.Scout), permission);
            Assert(decision.IsAllowed == granted.Contains(permission), $"Décision inattendue pour Scout/{permission}.");
        }
    }

    private static void RoleDenied(UserRole role)
    {
        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
            AssertDenied(Identity(role), permission, AuthorizationDenialReason.PermissionNotGranted);
    }

    private static void AdminPermissions(UserRole role)
    {
        AiPermission[] granted = [AiPermission.UseAdminAssistant, AiPermission.DetectDataAnomalies, AiPermission.ProposeDuplicateMerges, AiPermission.ReadAuditLogSummaries];
        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
        {
            AuthorizationDecision decision = Decide(Identity(role), permission);
            Assert(decision.IsAllowed == granted.Contains(permission), $"Décision inattendue pour {role}/{permission}.");
        }
    }

    private static void ManagerPermissions()
    {
        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
        {
            bool allowed = Decide(Identity(UserRole.Manager), permission).IsAllowed;
            Assert(allowed == (permission == AiPermission.UseManagerAssistant),
                $"Le Manager ne doit recevoir que sa capacité d’analyse, pas {permission}.");
        }
    }

    private static void OrganizationMayBeAbsent()
    {
        var identity = Identity(UserRole.Scout);
        Assert(identity.OrganizationId is null, "Le test doit représenter une organisation absente.");
        Assert(Decide(identity, AiPermission.SearchPlayers, new AiResourceDescriptor(OrganizationId: null)).IsAllowed,
            "Le contrôle de capacité n'est pas censé simuler une isolation organisationnelle inexistante.");
    }

    private static void DecisionUsesProviderIdentityNotSeparatePrivilegedContext()
    {
        var callerContext = new AssistantContext(Guid.NewGuid(), UserRole.SystemAdmin);
        var providerIdentity = Identity(UserRole.Player);
        Assert(callerContext.RequesterRole == UserRole.SystemAdmin, "Le contexte distinct doit déclarer SystemAdmin.");
        var provider = new StubIdentityProvider(_ => Task.FromResult<UserIdentity?>(providerIdentity));
        var service = new AiAuthorizationService(provider);

        foreach (AiPermission permission in Enum.GetValues<AiPermission>())
        {
            AuthorizationDecision decision = service.AuthorizeAsync(permission).GetAwaiter().GetResult();
            Assert(!decision.IsAllowed && decision.DenialReason == AuthorizationDenialReason.PermissionNotGranted,
                $"L'identité Player renvoyée par le fournisseur doit être refusée pour {permission}, indépendamment du contexte distinct.");
        }

        Assert(provider.CallCount == Enum.GetValues<AiPermission>().Length,
            "Chaque décision doit avoir utilisé l'identité renvoyée par le fournisseur.");
    }

    private static void InvalidPermissionDoesNotResolveIdentity()
    {
        var provider = new StubIdentityProvider(_ => throw new InvalidOperationException("Le fournisseur ne doit pas être appelé."));
        var service = new AiAuthorizationService(provider);
        AuthorizationDecision decision = service.AuthorizeAsync((AiPermission)999).GetAwaiter().GetResult();

        Assert(!decision.IsAllowed && decision.DenialReason == AuthorizationDenialReason.UnknownPermission,
            $"La permission inconnue doit être refusée explicitement, obtenu {decision}.");
        Assert(provider.CallCount == 0, "Le fournisseur a été interrogé pour une permission inconnue.");
    }

    private static void CancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new AiAuthorizationService(new StubIdentityProvider((token) => Task.FromCanceled<UserIdentity?>(token)));
        try
        {
            service.AuthorizeAsync(AiPermission.UseScoutAssistant, cancellationToken: cancellation.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }
        throw new InvalidOperationException("L'annulation du fournisseur n'a pas été propagée.");
    }

    private static void ProviderErrorPropagates()
    {
        var expected = new InvalidOperationException("synthetic identity failure");
        var service = new AiAuthorizationService(new StubIdentityProvider(_ => Task.FromException<UserIdentity?>(expected)));
        try
        {
            service.AuthorizeAsync(AiPermission.UseScoutAssistant).GetAwaiter().GetResult();
        }
        catch (InvalidOperationException actual) when (ReferenceEquals(actual, expected))
        {
            return;
        }
        throw new InvalidOperationException("L'erreur du fournisseur n'a pas été propagée.");
    }

    private static void Denied(UserIdentity? identity, AiPermission permission, AuthorizationDenialReason reason) =>
        AssertDenied(identity, permission, reason);

    private static void AssertDenied(UserIdentity? identity, AiPermission permission, AuthorizationDenialReason reason)
    {
        AuthorizationDecision decision = Decide(identity, permission);
        Assert(!decision.IsAllowed && decision.DenialReason == reason, $"Refus attendu ({reason}), obtenu {decision}.");
    }

    private static AuthorizationDecision Decide(UserIdentity? identity, AiPermission permission, AiResourceDescriptor? resource = null) =>
        new AiAuthorizationService(new StubIdentityProvider(_ => Task.FromResult(identity)))
            .AuthorizeAsync(permission, resource).GetAwaiter().GetResult();

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class StubIdentityProvider(Func<CancellationToken, Task<UserIdentity?>> factory) : ICurrentIdentityProvider
    {
        public int CallCount { get; private set; }

        public Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return factory(cancellationToken);
        }
    }
}
