# Guide d’intégration d’une page WinUI

Ce dépôt conserve la navigation existante sous `Carreer_manager/Services/Navigation`. N’ajoutez pas un second catalogue de routes.

## Ajouter une page

1. Créez `MaPage.xaml` et `MaPage.xaml.cs` dans `Carreer_manager/Pages/`, avec le namespace `Carreer_manager.Pages`.
2. Ajoutez une route `AppRoute` dans `Services/Navigation/NavigationCatalog.cs`, avec les rôles autorisés voulus.
3. Associez la clé de route au type de page dans le dictionnaire de `Services/Navigation/NavigationService.cs`.
4. Vérifiez le comportement selon les rôles et ajoutez les tests adaptés avant de présenter la page comme disponible.

`MainWindow` initialise le sélecteur de rôle et la navigation. Évitez de remplacer son flux sans motif fonctionnel et tests dédiés. Les routes qui pointent encore vers `PlaceholderPage` restent des espaces réservés, pas des fonctionnalités actives.

## Styles et composants

Les ressources historiques sont dans `Themes/`. Les ressources ajoutées par M1 sont chargées en complément dans `App.xaml` et utilisent des clés préfixées `Cm` (ex. `CmCardStyle`, `CmTextBrush`). Utilisez les ressources de carte, titres et texte secondaire plutôt que de dupliquer les couleurs dans chaque page.

Composants disponibles dans `Carreer_manager/Components/` :

- `EmptyState` affiche un état vide; son action est facultative et l’événement `ActionClick` doit être explicitement connecté.
- `LoadingState` affiche un indicateur de chargement indéterminé; ne l’utilisez que pendant un chargement réel.
- `StatCard` présente uniquement les valeurs, tendances et points de courbe fournis par l’appelant. Ne renseignez pas de chiffres de démonstration comme s’ils venaient de la base.
- `UiDialogs.ConfirmAsync` affiche une vraie `ContentDialog` modale et demande le `XamlRoot` de la page appelante.

Aucun composant de ce guide ne branche par lui-même une source de données, une commande de navigation, un service IA ou une notification applicative. Ces connexions doivent être implémentées et vérifiées avant d’annoncer leur disponibilité.

## Vérifications

Depuis la racine du dépôt, restaurez les dépendances, construisez `Carreer_manager.slnx` et lancez `tests/Carreer_manager.RepositoryTests`. En cas d’impossibilité d’accès au feed NuGet, signalez distinctement le blocage plutôt que de présenter une compilation comme réussie.
