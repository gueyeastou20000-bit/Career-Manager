using System;
using System.Collections.Generic;
using System.Linq;
using Carreer_manager.Pages;

namespace Carreer_manager.Navigation;

public static class NavigationCatalog
{
    private static readonly NavRole[] Everyone =
        { NavRole.Player, NavRole.Manager, NavRole.Organization, NavRole.Scout, NavRole.Admin };

    private static readonly NavRole[] Professionals =
        { NavRole.Manager, NavRole.Organization, NavRole.Scout, NavRole.Admin };

    // =====================================================================
    // CATALOGUE DES ROUTES
    // Pour brancher une page : remplacer typeof(PlaceholderPage) par la page
    // du membre concerné. Ne rien modifier d'autre.
    // =====================================================================
    public static readonly IReadOnlyList<NavItemDef> All = new List<NavItemDef>
    {
        new("dashboard",    "Tableau de bord", "\uE80F", typeof(HomePage),        Everyone),

        // Joueur
        new("profile",      "Mon profil",      "\uE77B", typeof(PlaceholderPage), new[] { NavRole.Player }),

        // Professionnels
        new("players",      "Joueurs",         "\uE716", typeof(PlaceholderPage), Professionals),
        new("squad",        "Effectif",        "\uE902", typeof(PlaceholderPage), new[] { NavRole.Organization }),
        new("matches",      "Matchs",          "\uE7FC", typeof(PlaceholderPage), Everyone),
        new("reports",      "Rapports",        "\uE9F9", typeof(PlaceholderPage), new[] { NavRole.Manager, NavRole.Scout, NavRole.Admin }),
        new("ai",           "Assistant IA",    "\uE99A", typeof(PlaceholderPage), new[] { NavRole.Manager, NavRole.Scout, NavRole.Admin }),

        // Administration
        new("validation",   "Validation",      "\uE73E", typeof(PlaceholderPage), new[] { NavRole.Admin }),
        new("users",        "Utilisateurs",    "\uE77B", typeof(PlaceholderPage), new[] { NavRole.Admin }),
        new("competitions", "Compétitions",    "\uE7C1", typeof(PlaceholderPage), new[] { NavRole.Admin }),

        // Bas du menu
        new("settings",     "Paramètres",      "\uE713", typeof(PlaceholderPage), Everyone, IsFooter: true),
        new("about",        "À propos",        "\uE946", typeof(InfoPage),        Everyone, IsFooter: true),
    };

    public static IEnumerable<NavItemDef> ItemsFor(NavRole role, bool footer) =>
        All.Where(i => i.IsFooter == footer && i.Roles.Contains(role));

    public static NavItemDef? Find(string tag) =>
        All.FirstOrDefault(i => i.Tag == tag);

    // Contrôle d'accès : une page non autorisée est refusée même si on l'appelle directement.
    public static bool IsAllowed(string tag, NavRole role) =>
        Find(tag)?.Roles.Contains(role) == true;
}