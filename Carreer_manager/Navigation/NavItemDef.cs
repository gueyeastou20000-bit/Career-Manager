using System;

namespace Carreer_manager.Navigation;

// Une entrée du menu : identifiant, titre, icône, page affichée, rôles autorisés.
public sealed record NavItemDef(
    string Tag,
    string Title,
    string Glyph,
    Type PageType,
    NavRole[] Roles,
    bool IsFooter = false);