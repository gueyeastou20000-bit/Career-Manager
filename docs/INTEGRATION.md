# Guide d'intégration d'une page (membre 1)

## 1. Créer sa page
Dans `Carreer_manager/Pages/`, créer `MaPage.xaml` et `MaPage.xaml.cs`
(namespace `Carreer_manager.Pages`).

## 2. La brancher dans le menu
Ouvrir `Carreer_manager/Navigation/NavigationCatalog.cs` et, sur **votre ligne uniquement**,
remplacer `typeof(PlaceholderPage)` par `typeof(MaPage)`.
Ne modifier ni `MainWindow.xaml`, ni `MainWindow.xaml.cs`.

## 3. Règles visuelles
- Aucune couleur écrite en dur : utiliser `CmBackgroundBrush`, `CmSurfaceBrush`,
  `CmPrimaryBrush`, `CmAccentBrush`, `CmTextBrush`, `CmTextMutedBrush`, `CmDangerBrush`.
- Cartes : `Style="{StaticResource CmCardStyle}"`.
- Titres : `CmSectionTitleStyle`. Texte secondaire : `CmMutedTextStyle`.
- Bouton principal : `CmPrimaryButtonStyle`.
- Marges de page : 24. Arrondis : 10 (cartes) / 14 (grandes zones).

## 4. Composants réutilisables
Ajouter dans la page : `xmlns:controls="using:Carreer_manager.Components"`

| Besoin | Utilisation |
|---|---|
| Carte statistique | `<controls:StatCard Title="" Value="" Trend="" Glyph="" IconBrush="" LineBrush="" />` |
| Liste vide | `<controls:EmptyState Title="" Message="" ActionText="" />` |
| Chargement | `<controls:LoadingState Message="Chargement..." />` |
| Confirmation | `bool ok = await UiDialogs.ConfirmAsync(XamlRoot, "Titre", "Message");` |
| Notification | `UiNotifications.Success("...")`, `.Warning(...)`, `.Error(...)`, `.Show(...)` |

## 5. Rôles et permissions
Les rôles autorisés d'une page sont définis dans `NavigationCatalog.cs` (colonne des rôles).
Une page non autorisée est refusée même si on tente d'y accéder directement.
Membre 3 : après la connexion, appeler `SetRole(...)` sur `MainWindow` pour reconstruire le menu.

## 6. Git
- Une branche par membre (`membreN/...`), jamais de commit direct sur `main`.
- Pull Request vers `main`, relue par le chef de groupe.
- Un commit par fonctionnalité, message du type `feat(module): description`.