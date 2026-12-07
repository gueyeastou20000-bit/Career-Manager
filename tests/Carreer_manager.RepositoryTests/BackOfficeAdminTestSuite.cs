using Carreer_manager.Enums;
using Carreer_manager.Services.AI;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Admin.Authorization;
using Carreer_manager.Services.AI.Admin.Contracts;
using Carreer_manager.Services.AI.Admin.Identity;
using Carreer_manager.Services.AI.Admin.Models;
using Carreer_manager.Services.AI.Admin.Services;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.AI.Orchestration;

namespace Carreer_manager.RepositoryTests;

internal static class BackOfficeAdminTestSuite
{
    private static readonly Guid TestRequesterId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Dictionary<Guid, AdminResolvedResourceScope> TestResourceScopes = new();
    public static void Run(Action<string, Action> check)
    {
        check("Admin : requÃªte nulle, GUID vide ou pagination hors bornes retourne InvalidRequest", () =>
        {
            var f = new Fixture();
            Assert(f.Assistant.RunAuditAsync(null).GetAwaiter().GetResult().Status == AdminOperationStatus.InvalidRequest, "RequÃªte nulle acceptÃ©e.");

            var emptyRequester = ValidRequest() with { Context = new AdminAuditContext(Guid.Empty) };
            Assert(f.Assistant.RunAuditAsync(emptyRequester).GetAwaiter().GetResult().Status == AdminOperationStatus.InvalidRequest, "RequesterId vide acceptÃ©.");

            var invalidPage = ValidRequest() with { Pagination = new AdminPagination(PageSize: AdminPagination.MaxPageSize + 1, Offset: 0) };
            Assert(f.Assistant.RunAuditAsync(invalidPage).GetAwaiter().GetResult().Status == AdminOperationStatus.InvalidRequest, "PageSize hors borne acceptÃ©e.");

            var invalidOffset = ValidRequest() with { Pagination = new AdminPagination(PageSize: 10, Offset: AdminPagination.MaxOffset + 1) };
            Assert(f.Assistant.RunAuditAsync(invalidOffset).GetAwaiter().GetResult().Status == AdminOperationStatus.InvalidRequest, "Offset hors borne acceptÃ©.");
        });

        check("Admin : ClaimedRole et AssistantContext.RequesterRole falsifiÃ©s sont ignorÃ©s", () =>
        {
            var f = new Fixture(identity: new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout));
            var forged = ValidRequest() with { Context = new AdminAuditContext(Guid.NewGuid(), ClaimedRole: UserRole.SystemAdmin) };

            AdminAuditResponse response = f.Assistant.RunAuditAsync(forged).GetAwaiter().GetResult();
            Assert(response.Status == AdminOperationStatus.Denied && f.Data.Calls == 0 && f.Provider.Calls == 0,
                $"Un rÃ´le dÃ©clarÃ© falsifiÃ© a contournÃ© l'autorisation (Status={response.Status}).");

            AssistantResponse ask = f.Assistant.AskAsync("Audit logs", new AssistantContext(Guid.NewGuid(), UserRole.SystemAdmin)).GetAwaiter().GetResult();
            Assert(ask.Sources.Count == 0 && f.Provider.Calls == 0, "AskAsync a fait confiance Ã  RequesterRole.");
        });

        check("Admin : FailClosedAdminResourceAuthorizer reste fermÃ© par dÃ©faut (Denied / Unavailable)", () =>
        {
            var authorizer = new FailClosedAdminResourceAuthorizer();
            var admin = new UserIdentity(Guid.NewGuid(), true, true, UserRole.SystemAdmin);
            var scout = new UserIdentity(Guid.NewGuid(), true, true, UserRole.Scout);
            var descriptor = new AiResourceDescriptor(ResourceType: "AdminAudit");

            Assert(authorizer.CheckAsync(scout, descriptor, Array.Empty<Guid>()).GetAwaiter().GetResult().Access == AiContextResourceAccess.Denied,
                "Un non-admin doit Ãªtre refusÃ©.");
            Assert(authorizer.CheckAsync(admin, new AiResourceDescriptor(), Array.Empty<Guid>()).GetAwaiter().GetResult().Access == AiContextResourceAccess.Denied,
                "Un descripteur vide doit Ãªtre refusÃ©.");
            Assert(authorizer.CheckAsync(admin, descriptor, Array.Empty<Guid>()).GetAwaiter().GetResult().Access == AiContextResourceAccess.Unverifiable,
                "Un pÃ©rimÃ¨tre sans source M3/M4 doit Ãªtre Unverifiable.");

            var f = new Fixture(resourceAuthorizer: authorizer);
            AdminAuditResponse response = f.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
            Assert(response.Status == AdminOperationStatus.Unavailable && f.Data.Calls == 0 && f.Provider.Calls == 0,
                $"Le mode fermÃ© par dÃ©faut aurait dÃ» retourner Unavailable (Status={response.Status}).");
        });

        check("Admin : donnÃ©es absentes ou inaccessibles retournent NoData ou Denied sans appeler le LLM", () =>
        {
            var fNoData = new Fixture(dataResult: AdminDataAccessResult.Failure(AdminDataAccessStatus.NoData, "no_data"));
            AdminAuditResponse noDataResp = fNoData.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
            Assert(noDataResp.Status == AdminOperationStatus.NoData && fNoData.Provider.Calls == 0, "NoData incorrect.");

            var fDenied = new Fixture(dataResult: AdminDataAccessResult.Failure(AdminDataAccessStatus.Denied, "resource_denied"));
            AdminAuditResponse deniedResp = fDenied.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
            Assert(deniedResp.Status == AdminOperationStatus.Denied && fDenied.Provider.Calls == 0, "Denied incorrect.");
        });

        check("Admin : crÃ©ation de ticket PendingReview sans exÃ©cution automatique aprÃ¨s approbation", () =>
        {
            var f = new Fixture();
            AdminAuditResponse audit = f.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();

            Assert(audit.Status == AdminOperationStatus.Success && audit.CreatedTickets.Count == 1,
                $"Attendu Success avec 1 ticket crÃ©Ã©, obtenu {audit.Status} (tickets={audit.CreatedTickets.Count}).");

            AdminAuditTicket ticket = audit.CreatedTickets[0];
            Assert(ticket.Status == AdminAuditTicketStatus.PendingReview, "Le ticket crÃ©Ã© doit Ãªtre PendingReview.");

            AdminValidationResult approval = f.Validator.ValidateDecisionAsync(
                new AdminValidationDecisionRequest(ticket.Id, AdminValidationDecision.Approve, "VÃ©rifiÃ© manuellement.", Guid.NewGuid())).GetAwaiter().GetResult();

            Assert(approval.Status == AdminOperationStatus.Success && approval.Ticket?.Status == AdminAuditTicketStatus.Approved,
                "L'approbation doit passer le ticket Ã  Approved.");
            Assert(approval.Ticket?.Status != AdminAuditTicketStatus.Applied,
                "Approved ne doit jamais exÃ©cuter/appliquer automatiquement la correction.");
            Assert(approval.Ticket?.DecisionHistory.Count == 1, "L'historique de dÃ©cision doit Ãªtre conservÃ©.");
        });

        check("Admin : transitions de statut valides et invalides des tickets", () =>
        {
            Assert(AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.PendingReview, AdminAuditTicketStatus.Approved), "PendingReview -> Approved doit Ãªtre valide.");
            Assert(AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.PendingReview, AdminAuditTicketStatus.Rejected), "PendingReview -> Rejected doit Ãªtre valide.");
            Assert(AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.PendingReview, AdminAuditTicketStatus.RevisionRequested), "PendingReview -> RevisionRequested doit Ãªtre valide.");
            Assert(AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.Approved, AdminAuditTicketStatus.Applied), "Approved -> Applied doit Ãªtre valide.");
            Assert(!AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.PendingReview, AdminAuditTicketStatus.Applied), "PendingReview -> Applied sans approbation doit Ãªtre interdit.");
            Assert(!AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.Rejected, AdminAuditTicketStatus.Approved), "Rejected -> Approved doit Ãªtre interdit.");
            Assert(!AdminTicketTransitions.CanTransition(AdminAuditTicketStatus.Applied, AdminAuditTicketStatus.Rejected), "Applied -> Rejected doit Ãªtre interdit.");
        });

        check("Admin : refus d'une proposition et rejet d'une approbation sans identitÃ© vÃ©rifiÃ©e", () =>
        {
            var f = new Fixture();
            AdminAuditResponse audit = f.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
            Guid ticketId = audit.CreatedTickets[0].Id;

            AdminValidationResult reject = f.Validator.ValidateDecisionAsync(
                new AdminValidationDecisionRequest(ticketId, AdminValidationDecision.Reject, "Faux positif.", Guid.NewGuid())).GetAwaiter().GetResult();
            Assert(reject.Status == AdminOperationStatus.Success && reject.Ticket?.Status == AdminAuditTicketStatus.Rejected,
                "Le refus de proposition a Ã©chouÃ©.");

            // Tentative d'approbation par un utilisateur non authentifiÃ©
            var unauthValidator = new AdminActionValidator(
                new StubIdentityProvider(null),
                new AiAuthorizationService(new StubIdentityProvider(null)),
                f.Tickets,
                f.Logger);

            AdminValidationResult denied = unauthValidator.ValidateDecisionAsync(
                new AdminValidationDecisionRequest(ticketId, AdminValidationDecision.Approve, "Tentative non authentifiÃ©e.", Guid.NewGuid())).GetAwaiter().GetResult();
            Assert(denied.Status == AdminOperationStatus.Denied, "Une approbation sans identitÃ© vÃ©rifiÃ©e aurait dÃ» Ãªtre refusÃ©e.");
        });

        check("Admin : propagation de l'annulation et gestion sÃ©curisÃ©e des erreurs", () =>
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var fCancel = new Fixture();
            AdminAuditResponse cancelled = fCancel.Assistant.RunAuditAsync(ValidRequest(), cts.Token).GetAwaiter().GetResult();
            Assert(cancelled.Status == AdminOperationStatus.Cancelled && fCancel.Provider.Calls == 0, "Annulation non propagÃ©e.");

            var fError = new Fixture(throwOnData: new InvalidOperationException("secret_internal_sql_diagnostic"));
            AdminAuditResponse errorResp = fError.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
            Assert(errorResp.Status == AdminOperationStatus.Error && !errorResp.ReasonCode.Contains("secret", StringComparison.Ordinal),
                "Une erreur interne sensible a fuitÃ©.");
        });

        check("M3 : mapping explicite des 8 rÃ´les et prÃ©vention du conflit numÃ©rique Player/Scout", () =>
        {
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.Player, out UserRole rPlayer) && rPlayer == UserRole.Player && rPlayer != UserRole.Scout,
                "Player M3 (0) ne doit jamais Ãªtre mappÃ© vers Scout (0).");
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.Scout, out UserRole rScout) && rScout == UserRole.Scout, "Scout mal mappÃ©.");
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.Manager, out UserRole rManager) && rManager == UserRole.Manager, "Manager mal mappÃ©.");
            Assert(!M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.Analyst, out _), "Analyst ne doit pas avoir de correspondance implicite.");
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.VideoAnalyst, out UserRole rVideo) && rVideo == UserRole.VideoAnalyst, "VideoAnalyst mal mappÃ©.");
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.DataModerator, out UserRole rMod) && rMod == UserRole.DataModerator, "DataModerator mal mappÃ©.");
            Assert(!M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.Admin, out _), "Admin M3 ne doit pas Ãªtre confondu avec DataModerator ou SystemAdmin.");
            Assert(M3RoleMapper.TryMapToLegacyRole(M3CanonicalRole.SystemAdmin, out UserRole rSys) && rSys == UserRole.SystemAdmin, "SystemAdmin mal mappÃ©.");
            Assert(!M3RoleMapper.TryMapToLegacyRole((M3CanonicalRole)99, out _), "Une valeur entiÃ¨re inconnue a Ã©tÃ© acceptÃ©e.");
        });

        check("M3 : identitÃ© non authentifiÃ©e, suspendue ou en attente est refusÃ©e avant donnÃ©es et LLM", () =>
        {
            foreach (M3IdentityContext invalidCtx in new[]
            {
                M3Context(isAuthenticated: false, status: M3IdentityStatusCode.Unauthenticated),
                M3Context(accountStatus: M3AccountStatus.Suspended, status: M3IdentityStatusCode.AccountSuspended, isAccountActive: false),
                M3Context(accountStatus: M3AccountStatus.PendingValidation, status: M3IdentityStatusCode.AccountPendingValidation, isAccountActive: false)
            })
            {
                var f = new M3Fixture(invalidCtx);
                Assert(f.IdentityAdapter.GetCurrentIdentityAsync().GetAwaiter().GetResult() is null, "L'adaptateur aurait dÃ» retourner null.");
                AdminAuditResponse resp = f.Assistant.RunAuditAsync(ValidRequest()).GetAwaiter().GetResult();
                Assert(resp.Status == AdminOperationStatus.Denied && f.Data.Calls == 0 && f.Provider.Calls == 0,
                    $"AccÃ¨s non refusÃ© pour statut {invalidCtx.StatusCode} (Status={resp.Status}).");
            }
        });

        check("M3 : DataModerator sans permission globale est limitÃ© Ã  son organisation et ses clubs", () =>
        {
            Guid orgA = Guid.NewGuid();
            Guid orgB = Guid.NewGuid();
            Guid club1 = Guid.NewGuid();
            Guid club2 = Guid.NewGuid();
            Guid club3 = Guid.NewGuid();

            // MÃªme avec HasGlobalScope = true dans M3, l'absence de "audit.global" bloque le global.
            var ctx = M3Context(
                role: M3CanonicalRole.DataModerator,
                orgId: orgA,
                hasGlobalScope: true,
                attachedClubIds: [club1, club2],
                permissions: [M3AdminPermissions.AiAdminUse, M3AdminPermissions.AuditRead, M3AdminPermissions.AuditWrite]);

            var fSameOrg = new M3Fixture(ctx);
            AdminAuditResponse okOrg = fSameOrg.Assistant.RunAuditAsync(RequestWithOrg(orgA)).GetAwaiter().GetResult();
            Assert(okOrg.Status == AdminOperationStatus.Success, $"L'audit sur son organisation aurait dÃ» rÃ©ussir ({okOrg.Status}).");

            var fClub1 = new M3Fixture(ctx, new StubClubOrganizationVerifier(orgA, club1, club2));
            AdminAuditResponse okClub = fClub1.Assistant.RunAuditAsync(RequestWithClub(orgA, club1)).GetAwaiter().GetResult();
            Assert(okClub.Status == AdminOperationStatus.Success, "L'audit sur un club autorisÃ© aurait dÃ» rÃ©ussir.");

            var fOtherOrg = new M3Fixture(ctx);
            AdminAuditResponse deniedOrg = fOtherOrg.Assistant.RunAuditAsync(RequestWithOrg(orgB)).GetAwaiter().GetResult();
            Assert(deniedOrg.Status == AdminOperationStatus.Denied && fOtherOrg.Data.Calls == 0 && fOtherOrg.Provider.Calls == 0,
                "DataModerator sans permission globale ne doit pas accÃ©der Ã  une autre organisation.");

            var fOtherClub = new M3Fixture(ctx, new StubClubOrganizationVerifier(orgA, club1, club2));
            AdminAuditResponse deniedClub = fOtherClub.Assistant.RunAuditAsync(RequestWithClub(orgA, club3)).GetAwaiter().GetResult();
            Assert(deniedClub.Status == AdminOperationStatus.Denied && fOtherClub.Data.Calls == 0 && fOtherClub.Provider.Calls == 0,
                "DataModerator ne doit pas accÃ©der Ã  un club non rattachÃ©.");

            var fUnscoped = new M3Fixture(ctx);
            AdminAuditResponse unscoped = fUnscoped.Assistant.RunAuditAsync(RequestWithoutOrgOrClub()).GetAwaiter().GetResult();
            Assert(unscoped.Status == AdminOperationStatus.Unavailable && fUnscoped.Data.Calls == 0 && fUnscoped.Provider.Calls == 0,
                "Un audit sans pÃ©rimÃ¨tre explicite et sans permission globale doit Ãªtre bloquÃ© (Unavailable).");
        });

        check("M3 : contrÃ´le strict organisation/club sans confusion d'identifiants ni supposition", () =>
        {
            Guid orgA = Guid.NewGuid();
            Guid clubInOrgA = Guid.NewGuid();
            Guid clubInOtherOrg = Guid.NewGuid();

            var ctx = M3Context(
                role: M3CanonicalRole.DataModerator,
                orgId: orgA,
                hasGlobalScope: false,
                attachedClubIds: [clubInOrgA, clubInOtherOrg],
                permissions: [M3AdminPermissions.AiAdminUse, M3AdminPermissions.AuditRead]);

            // 1. Club appartenant Ã  l'organisation autorisÃ©e
            var verifier = new StubClubOrganizationVerifier(orgA, clubInOrgA);
            var fOk = new M3Fixture(ctx, verifier);
            Assert(fOk.Assistant.RunAuditAsync(RequestWithClub(orgA, clubInOrgA)).GetAwaiter().GetResult().Status == AdminOperationStatus.Success,
                "Club appartenant Ã  l'organisation autorisÃ©e refusÃ©.");

            // 2. Club dans AttachedClubIds mais appartenant Ã  une autre organisation
            var fWrongOrgClub = new M3Fixture(ctx, verifier);
            var respWrongOrg = fWrongOrgClub.Assistant.RunAuditAsync(RequestWithClub(orgA, clubInOtherOrg)).GetAwaiter().GetResult();
            Assert(respWrongOrg.Status == AdminOperationStatus.Denied && fWrongOrgClub.Data.Calls == 0 && fWrongOrgClub.Provider.Calls == 0,
                "Un club d'une autre organisation doit Ãªtre refusÃ©.");

            // 3. Club absent de AttachedClubIds (mÃªme si ClubId == orgA, pas de confusion Club/Org)
            var fNotAttached = new M3Fixture(ctx, new StubClubOrganizationVerifier(orgA, orgA));
            var respNotAttached = fNotAttached.Assistant.RunAuditAsync(RequestWithClub(orgA, orgA)).GetAwaiter().GetResult();
            Assert(respNotAttached.Status == AdminOperationStatus.Denied && fNotAttached.Data.Calls == 0 && fNotAttached.Provider.Calls == 0,
                "Un ClubId Ã©gal Ã  OrganizationId mais absent de AttachedClubIds ne doit pas Ãªtre confondu.");

            // 4. Relation organisation/club impossible Ã  vÃ©rifier (pas de vÃ©rifieur)
            var fNoVerifier = new M3Fixture(ctx, clubVerifier: null);
            var respUnverifiable = fNoVerifier.Assistant.RunAuditAsync(RequestWithClub(orgA, clubInOrgA)).GetAwaiter().GetResult();
            Assert(respUnverifiable.Status == AdminOperationStatus.Unavailable && fNoVerifier.Data.Calls == 0 && fNoVerifier.Provider.Calls == 0,
                "Sans vÃ©rifieur org/club, l'accÃ¨s doit rester Unverifiable (Unavailable).");
        });

        check("M3 : DataModerator avec permission globale explicite accÃ¨de au pÃ©rimÃ¨tre global", () =>
        {
            Guid orgA = Guid.NewGuid();
            Guid orgB = Guid.NewGuid();
            var ctx = M3Context(
                role: M3CanonicalRole.DataModerator,
                orgId: orgA,
                hasGlobalScope: true,
                permissions: [M3AdminPermissions.AiAdminUse, M3AdminPermissions.AuditRead, M3AdminPermissions.ProposedGlobalAuditScope]);

            var f = new M3Fixture(ctx);
            AdminAuditResponse resp = f.Assistant.RunAuditAsync(RequestWithOrg(orgB)).GetAwaiter().GetResult();
            Assert(resp.Status == AdminOperationStatus.Success, $"AccÃ¨s global explicite refusÃ© ({resp.Status}).");
        });

        check("M3 : DataModerator sans organisation vÃ©rifiable et permission absente sont refusÃ©s", () =>
        {
            var noOrgCtx = M3Context(
                role: M3CanonicalRole.DataModerator,
                orgId: null,
                hasGlobalScope: true,
                permissions: [M3AdminPermissions.AiAdminUse, M3AdminPermissions.AuditRead]);
            var fNoOrg = new M3Fixture(noOrgCtx);
            AdminAuditResponse respNoOrg = fNoOrg.Assistant.RunAuditAsync(RequestWithOrg(Guid.NewGuid())).GetAwaiter().GetResult();
            Assert(respNoOrg.Status == AdminOperationStatus.Denied && fNoOrg.Data.Calls == 0 && fNoOrg.Provider.Calls == 0,
                "DataModerator sans organisation vÃ©rifiable doit Ãªtre refusÃ©.");

            var noPermCtx = M3Context(
                role: M3CanonicalRole.DataModerator,
                orgId: Guid.NewGuid(),
                hasGlobalScope: false,
                permissions: [M3AdminPermissions.AuditRead]);
            var fNoPerm = new M3Fixture(noPermCtx);
            AdminAuditResponse respNoPerm = fNoPerm.Assistant.RunAuditAsync(RequestWithOrg(noPermCtx.OrganizationId!.Value)).GetAwaiter().GetResult();
            Assert(respNoPerm.Status == AdminOperationStatus.Denied && fNoPerm.Data.Calls == 0 && fNoPerm.Provider.Calls == 0,
                "L'absence de permission ai.admin.use doit Ãªtre refusÃ©e.");
        });

        check("M3 : rÃ´le falsifiÃ© dans AdminAuditRequest et annulation via CancellationToken", () =>
        {
            var playerCtx = M3Context(role: M3CanonicalRole.Player, orgId: Guid.NewGuid(), permissions: Array.Empty<string>());
            var fForged = new M3Fixture(playerCtx);
            var forgedReq = ValidRequest() with { Context = new AdminAuditContext(Guid.NewGuid(), ClaimedRole: UserRole.SystemAdmin, OrganizationId: playerCtx.OrganizationId, CorrelationId: Guid.NewGuid()) };
            AdminAuditResponse forgedResp = fForged.Assistant.RunAuditAsync(forgedReq).GetAwaiter().GetResult();
            Assert(forgedResp.Status == AdminOperationStatus.Denied && fForged.Data.Calls == 0 && fForged.Provider.Calls == 0,
                "Un Player avec ClaimedRole=SystemAdmin doit Ãªtre refusÃ©.");

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var fCancel = new M3Fixture(M3Context(role: M3CanonicalRole.SystemAdmin, hasGlobalScope: true, permissions: [M3AdminPermissions.AiAdminUse]));
            AdminAuditResponse cancelResp = fCancel.Assistant.RunAuditAsync(ValidRequest(), cts.Token).GetAwaiter().GetResult();
            Assert(cancelResp.Status == AdminOperationStatus.Cancelled && fCancel.Data.Calls == 0 && fCancel.Provider.Calls == 0,
                "L'annulation via CancellationToken n'a pas interrompu le flux M3.");
        });
    }

    private static AdminAuditRequest ValidRequest() =>
        RequestWithOrg(Guid.NewGuid());

    private static AdminAuditRequest RequestWithOrg(Guid orgId) =>
        new(
            AuditType: AdminAuditType.DataQuality,
            Context: new AdminAuditContext(
                RequesterId: TestRequesterId,
                ClaimedRole: null,
                OrganizationId: orgId,
                CorrelationId: Guid.NewGuid(),
                RequestedAt: DateTimeOffset.UtcNow),
            TargetResourceIds: [RegisterOrganizationResource(orgId)],
            Filter: new AdminAuditFilter(ResourceType: "Player"),
            Pagination: new AdminPagination(PageSize: 10, Offset: 0),
            Prompt: "Analyser la qualitÃ© des profils.");

    

    private static AdminAuditRequest RequestWithClub(Guid orgId, Guid clubId) =>
        new(
            AuditType: AdminAuditType.DataQuality,
            Context: new AdminAuditContext(
                RequesterId: TestRequesterId,
                ClaimedRole: null,
                OrganizationId: orgId,
                ClubId: clubId,
                CorrelationId: Guid.NewGuid(),
                RequestedAt: DateTimeOffset.UtcNow),
            TargetResourceIds: [RegisterClubResource(orgId, clubId)],
            Filter: new AdminAuditFilter(ResourceType: "Player"),
            Pagination: new AdminPagination(PageSize: 10, Offset: 0),
            Prompt: "Analyser la qualité des profils du club.");

    private static AdminAuditRequest RequestWithoutOrgOrClub() =>
        new(
            AuditType: AdminAuditType.DataQuality,
            Context: new AdminAuditContext(
                RequesterId: TestRequesterId,
                ClaimedRole: null,
                OrganizationId: null,
                ClubId: null,
                CorrelationId: Guid.NewGuid(),
                RequestedAt: DateTimeOffset.UtcNow),
            Filter: new AdminAuditFilter(ResourceType: "Player"),
            Pagination: new AdminPagination(PageSize: 10, Offset: 0),
            Prompt: "Audit global.");

    private static M3IdentityContext M3Context(
        M3CanonicalRole role = M3CanonicalRole.DataModerator,
        bool isAuthenticated = true,
        M3IdentityStatusCode status = M3IdentityStatusCode.Authenticated,
        M3AccountStatus accountStatus = M3AccountStatus.Active,
        bool isAccountActive = true,
        Guid? orgId = null,
        bool hasGlobalScope = false,
        IReadOnlyList<Guid>? attachedClubIds = null,
        IReadOnlyList<string>? permissions = null) =>
        new(
            IsAuthenticated: isAuthenticated,
            StatusCode: status,
            StatusMessage: null,
            UserId: TestRequesterId,
            FullName: "Test User",
            Email: "test@local",
            Role: role,
            AccountStatus: accountStatus,
            IsAccountActive: isAccountActive,
            OrganizationId: orgId,
            LinkedPlayerId: null,
            HasGlobalScope: hasGlobalScope,
            AttachedClubIds: attachedClubIds ?? Array.Empty<Guid>(),
            AccessibleLeagueIds: Array.Empty<Guid>(),
            AccessibleCompetitionIds: Array.Empty<Guid>(),
            Permissions: permissions ?? Array.Empty<string>());

    private static Guid RegisterOrganizationResource(Guid organizationId)
    {
        Guid resourceId = Guid.NewGuid();
        TestResourceScopes[resourceId] = new AdminResolvedResourceScope(resourceId, "Player", organizationId, null, true);
        return resourceId;
    }

    private static Guid RegisterClubResource(Guid organizationId, Guid clubId)
    {
        Guid resourceId = Guid.NewGuid();
        TestResourceScopes[resourceId] = new AdminResolvedResourceScope(resourceId, "Player", organizationId, clubId, true);
        return resourceId;
    }

    private sealed class FakeM3IdentityService(M3IdentityContext context) : IM3IdentityAccessService
    {
        public Task<M3IdentityContext> GetCurrentContextAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(context);
        }
    }

    private sealed class StubAdminResourceScopeResolver : IAdminResourceScopeResolver
    {
        public Task<IReadOnlyList<AdminResolvedResourceScope>> ResolveAsync(
            string resourceType,
            IReadOnlyList<Guid> resourceIds,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<AdminResolvedResourceScope>>(
                resourceIds.Select(id => TestResourceScopes.TryGetValue(id, out AdminResolvedResourceScope? scope)
                    ? scope
                    : new AdminResolvedResourceScope(id, resourceType, null, null, false)).ToArray());
        }
    }

    private sealed class StubClubOrganizationVerifier(Guid expectedOrgId, params Guid[] allowedClubs) : IClubOrganizationVerifier
    {
        private readonly HashSet<Guid> _allowedClubs = [.. allowedClubs];

        public Task<ClubOrganizationVerificationStatus> VerifyClubInOrganizationAsync(
            Guid clubId,
            Guid organizationId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (organizationId != expectedOrgId)
                return Task.FromResult(ClubOrganizationVerificationStatus.DoesNotBelongToOrganization);

            return Task.FromResult(_allowedClubs.Contains(clubId)
                ? ClubOrganizationVerificationStatus.BelongsToOrganization
                : ClubOrganizationVerificationStatus.DoesNotBelongToOrganization);
        }
    }

    private sealed class M3Fixture
    {
        public M3CurrentIdentityProviderAdapter IdentityAdapter { get; }
        public StubDataProvider Data { get; }
        public StubProvider Provider { get; } = new();
        public BackOfficeAdminAssistant Assistant { get; }

        public M3Fixture(
            M3IdentityContext m3Context,
            IClubOrganizationVerifier? clubVerifier = null,
            IAdminResourceScopeResolver? resourceScopeResolver = null)
        {
            var m3Service = new FakeM3IdentityService(m3Context);
            IdentityAdapter = new M3CurrentIdentityProviderAdapter(m3Service);
            var authService = new AiAuthorizationService(IdentityAdapter);
            var authorizer = new M3AdminResourceAuthorizer(
                m3Service,
                clubVerifier,
                resourceScopeResolver ?? new StubAdminResourceScopeResolver());

            Data = new StubDataProvider(
                AdminDataAccessResult.Success(
                [
                    new AdminAuditRecord("Player", Guid.NewGuid(), new Dictionary<string, string?> { ["PrimaryPosition"] = "" })
                ]),
                null);

            var policy = new AiContextPolicy(
                maxItems: 50,
                maxFieldCharacters: 500,
                maxContextCharacters: 8000,
                allowedFields: ["PrimaryPosition"],
                allowedSensitivities: [AiContextSensitivity.Internal]);

            var contextEngine = new AiContextEngine(
                IdentityAdapter,
                authService,
                authorizer,
                new AdminAuditContextDataProvider(Data),
                policy);

            Assistant = new BackOfficeAdminAssistant(
                IdentityAdapter,
                authService,
                authorizer,
                Data,
                new StubQualityAnalyzer(),
                new StubAnomalyService(),
                new InMemoryTicketRepository(),
                new AiOrchestrator(contextEngine, Provider),
                new InMemoryAuditLogger());
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class Fixture
    {
        public StubDataProvider Data { get; }
        public InMemoryTicketRepository Tickets { get; } = new();
        public InMemoryAuditLogger Logger { get; } = new();
        public StubProvider Provider { get; } = new();
        public BackOfficeAdminAssistant Assistant { get; }
        public AdminActionValidator Validator { get; }

        public Fixture(
            UserIdentity? identity = null,
            IAiContextResourceAuthorizer? resourceAuthorizer = null,
            AdminDataAccessResult? dataResult = null,
            Exception? throwOnData = null)
        {
            UserIdentity resolvedIdentity = identity ?? new UserIdentity(TestRequesterId, true, true, UserRole.DataModerator);
            var identityProvider = new StubIdentityProvider(resolvedIdentity);
            var authService = new AiAuthorizationService(identityProvider);
            IAiContextResourceAuthorizer authorizer = resourceAuthorizer ?? new TestAllowAuthorizer();

            Data = new StubDataProvider(
                dataResult ?? AdminDataAccessResult.Success(
                [
                    new AdminAuditRecord("Player", Guid.NewGuid(), new Dictionary<string, string?> { ["PrimaryPosition"] = "" })
                ]),
                throwOnData);

            var policy = new AiContextPolicy(
                maxItems: 50,
                maxFieldCharacters: 500,
                maxContextCharacters: 8000,
                allowedFields: ["PrimaryPosition"],
                allowedSensitivities: [AiContextSensitivity.Internal]);

            var contextEngine = new AiContextEngine(
                identityProvider,
                authService,
                authorizer,
                new AdminAuditContextDataProvider(Data),
                policy);

            var orchestrator = new AiOrchestrator(contextEngine, Provider);
            Assistant = new BackOfficeAdminAssistant(
                identityProvider,
                authService,
                authorizer,
                Data,
                new StubQualityAnalyzer(),
                new StubAnomalyService(),
                Tickets,
                orchestrator,
                Logger);

            Validator = new AdminActionValidator(identityProvider, authService, Tickets, Logger);
        }
    }

    private sealed class StubIdentityProvider(UserIdentity? identity) : ICurrentIdentityProvider
    {
        public Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(identity);
    }

    private sealed class TestAllowAuthorizer : IAiContextResourceAuthorizer
    {
        public Task<AiContextResourceDecision> CheckAsync(
            UserIdentity trustedIdentity,
            AiResourceDescriptor resource,
            IReadOnlyList<Guid> resourceIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult(AiContextResourceDecision.Allow);
    }

    private sealed class StubDataProvider(AdminDataAccessResult result, Exception? toThrow) : IAdminAuditDataProvider
    {
        public int Calls { get; private set; }

        public Task<AdminDataAccessResult> GetAuthorizedRecordsAsync(
            AdminAuditRequest request,
            UserIdentity trustedIdentity,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            if (toThrow is not null)
                throw toThrow;
            return Task.FromResult(result);
        }
    }

    private sealed class StubQualityAnalyzer : IDataQualityAnalyzer
    {
        public Task<AdminAnalysisResult> AnalyzeAsync(IReadOnlyList<AdminAuditRecord> records, CancellationToken cancellationToken = default)
        {
            var finding = new AdminAnalysisFinding(
                ResultId: Guid.NewGuid(),
                FindingType: "MissingRequiredField",
                Severity: AdminFindingSeverity.High,
                Confidence: AdminConfidenceLevel.High,
                Explanation: "Le champ PrimaryPosition est vide.",
                AffectedResourceIds: [records[0].ResourceId],
                Evidence: [new AdminEvidenceReference("Player", records[0].ResourceId, "PrimaryPosition", "")],
                Recommendation: "Compléter la position principale.",
                ProposedCorrection: new AdminProposedCorrection(
                    ["PrimaryPosition"],
                    new Dictionary<string, string?> { ["PrimaryPosition"] = "" },
                    new Dictionary<string, string?> { ["PrimaryPosition"] = "Unknown" },
                    "Position requise manquante."));

            return Task.FromResult(AdminAnalysisResult.Success([finding]));
        }
    }

    private sealed class StubAnomalyService : IAnomalyDetectionService
    {
        public Task<AdminAnalysisResult> DetectAsync(IReadOnlyList<AdminAuditRecord> records, CancellationToken cancellationToken = default)
            => Task.FromResult(AdminAnalysisResult.Success(Array.Empty<AdminAnalysisFinding>()));
    }

    private sealed class InMemoryTicketRepository : IAdminAuditTicketRepository
    {
        private readonly Dictionary<Guid, AdminAuditTicket> _store = new();

        public Task<AdminAuditTicket> CreateAsync(AdminAuditTicket ticket, CancellationToken cancellationToken = default)
        {
            _store[ticket.Id] = ticket;
            return Task.FromResult(ticket);
        }

        public Task<AdminAuditTicket?> GetByIdAsync(Guid ticketId, CancellationToken cancellationToken = default)
            => Task.FromResult(_store.GetValueOrDefault(ticketId));

        public Task<AdminTicketPage> SearchAsync(AdminTicketQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult(new AdminTicketPage(_store.Values.ToArray(), false));

        public Task<bool> TryTransitionStatusAsync(Guid ticketId, AdminAuditTicketStatus newStatus, AdminTicketDecisionRecord decisionRecord, CancellationToken cancellationToken = default)
        {
            if (!_store.TryGetValue(ticketId, out AdminAuditTicket? ticket))
                return Task.FromResult(false);

            ticket.Status = newStatus;
            ticket.ReviewedBy = decisionRecord.ActorUserId;
            ticket.ReviewedAt = decisionRecord.DecidedAt;
            ticket.ReviewComment = decisionRecord.Justification;
            ticket.DecisionHistory.Add(decisionRecord);
            return Task.FromResult(true);
        }
    }

    private sealed class InMemoryAuditLogger : IAdminAuditLogger
    {
        public List<AdminAuditLogEntry> Entries { get; } = new();

        public Task LogAsync(AdminAuditLogEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }

    private sealed class StubProvider : IAiProvider
    {
        public int Calls { get; private set; }

        public Task<AiChatResponse> SendAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new AiChatResponse(
                "Synthèse consultative d'audit générée.",
                new AiModelInfo("fixture-model", "fixture", AiModelFamily.Gemini),
                "req_admin_test"));
        }
    }
}
