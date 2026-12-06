using Carreer_manager.Services.Matches;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Carreer_manager.Components;

/// <summary>
/// Import de données de match depuis un fichier JSON ou CSV (ou un contenu collé).
/// Le contenu est d'abord vérifié ; l'import n'écrit rien tant qu'il reste une erreur.
/// </summary>
public static class MatchImportDialog
{
    /// <summary>Affiche la boîte d'import ; renvoie le rapport si des données ont été importées.</summary>
    public static async Task<MatchImportReport?> ShowAsync(XamlRoot root, IMatchImportService service)
    {
        MatchImportReport? imported = null;

        var format = new RadioButtons { Header = "Format", MaxColumns = 2 };
        format.Items.Add("JSON");
        format.Items.Add("CSV");
        format.SelectedIndex = 0;

        var path = new TextBox { PlaceholderText = @"Chemin du fichier, ex. C:\Imports\matchs.json", HorizontalAlignment = HorizontalAlignment.Stretch };
        var load = new Button { Content = "Charger", Style = Style("CM.SecondaryButton") };
        var pathRow = new Grid { ColumnSpacing = 8 };
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        pathRow.Children.Add(path);
        Grid.SetColumn(load, 1);
        pathRow.Children.Add(load);

        var content = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 12,
            Height = 260,
            PlaceholderText = "Collez ici le contenu JSON ou CSV, ou chargez un fichier."
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(content, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(content, ScrollBarVisibility.Auto);

        var templates = new MenuFlyout();
        void AddTemplate(string label, int formatIndex, Func<string> text)
        {
            var entry = new MenuFlyoutItem { Text = label };
            entry.Click += (_, _) => { format.SelectedIndex = formatIndex; content.Text = text(); };
            templates.Items.Add(entry);
        }
        AddTemplate("Modèle JSON (match complet)", 0, () => service.JsonTemplate);
        AddTemplate("Modèle CSV — matchs", 1, () => service.GetCsvTemplate(CsvImportKind.Matches));
        AddTemplate("Modèle CSV — performances", 1, () => service.GetCsvTemplate(CsvImportKind.Performances));
        AddTemplate("Modèle CSV — événements", 1, () => service.GetCsvTemplate(CsvImportKind.Events));
        var templateButton = new DropDownButton { Content = "Insérer un modèle", Flyout = templates };

        var check = new Button { Content = "Vérifier", Style = Style("CM.SecondaryButton") };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(check);
        actions.Children.Add(templateButton);

        var result = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

        var panel = new StackPanel { Spacing = 12, Width = 720 };
        panel.Children.Add(new TextBlock
        {
            Text = "Compétitions, clubs et joueurs sont désignés par leur identifiant ou leur nom exact. " +
                   "Un match existant est complété via « matchId ». Tout le fichier est vérifié avant l'écriture : " +
                   "en cas d'erreur, rien n'est importé.",
            TextWrapping = TextWrapping.Wrap,
            Style = Style("CM.MutedText")
        });
        panel.Children.Add(format);
        panel.Children.Add(MatchUi.Field("Fichier", pathRow));
        panel.Children.Add(content);
        panel.Children.Add(actions);
        panel.Children.Add(result);

        var dialog = MatchUi.Dialog(root, "Importer des données de match", panel, "Importer");
        dialog.CloseButtonText = "Fermer";

        MatchImportFormat Format() => format.SelectedIndex == 1 ? MatchImportFormat.Csv : MatchImportFormat.Json;

        void Show(MatchImportReport report)
        {
            result.Inlines.Clear();
            void Line(string text, string? brushKey = null, bool bold = false)
            {
                var run = new Microsoft.UI.Xaml.Documents.Run { Text = text + Environment.NewLine };
                if (brushKey is not null) run.Foreground = MatchUi.Brush(brushKey);
                if (bold) run.FontWeight = FontWeights.SemiBold;
                result.Inlines.Add(run);
            }

            if (report.Imported) Line("Import terminé : " + report.Summary, "CM.LightGreenBrush", bold: true);
            else if (report.IsValid) Line("Contenu valide, prêt à importer : " + report.Summary, "CM.LightGreenBrush", bold: true);
            else Line($"{report.Errors.Count} erreur(s) : rien ne sera importé.", "CM.WarningBrush", bold: true);

            foreach (var e in report.Errors.Take(50)) Line("• " + e, "CM.WarningBrush");
            if (report.Errors.Count > 50) Line($"… et {report.Errors.Count - 50} autre(s) erreur(s).", "CM.WarningBrush");
            foreach (var w in report.Warnings.Take(20)) Line("⚠ " + w, "CM.InfoBrush");
        }

        load.Click += (_, _) =>
        {
            var file = path.Text.Trim().Trim('"');
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists) throw new FileNotFoundException();
                if (info.Length > service.MaxContentLength * 4L) throw new IOException("Fichier trop volumineux.");
                content.Text = File.ReadAllText(file);
                if (info.Extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)) format.SelectedIndex = 1;
                else if (info.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)) format.SelectedIndex = 0;
                result.Text = string.Empty;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                result.Text = ex is FileNotFoundException ? "Fichier introuvable." : $"Lecture impossible : {ex.Message}";
            }
        };

        check.Click += (_, _) => Show(service.Validate(content.Text, Format()));

        dialog.PrimaryButtonClick += (_, args) =>
        {
            var report = service.Import(content.Text, Format());
            Show(report);
            if (report.Imported)
            {
                imported = report;
                dialog.PrimaryButtonText = string.Empty; // empêche un second import du même contenu
            }
            args.Cancel = true; // laisse le rapport affiché ; l'utilisateur ferme lui-même
        };

        await dialog.ShowAsync();
        return imported;
    }

    private static Style Style(string key) => (Style)Application.Current.Resources[key];
}
