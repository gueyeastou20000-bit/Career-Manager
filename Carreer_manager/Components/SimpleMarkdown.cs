using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace Carreer_manager.Components;

/// <summary>
/// Affiche le Markdown simple renvoyé par l'IA (titres, listes, gras, tableaux) dans un RichTextBlock.
/// Volontairement minimal : aucun lien ni image n'est rendu cliquable.
/// </summary>
public static class SimpleMarkdown
{
    public static void Render(RichTextBlock target, string? markdown)
    {
        target.Blocks.Clear();
        if (string.IsNullOrWhiteSpace(markdown)) return;

        foreach (string rawLine in markdown.Replace("\r", string.Empty).Split('\n'))
        {
            string line = rawLine.TrimEnd();
            if (line.Length == 0) continue;
            string trimmed = line.TrimStart();

            if (trimmed.StartsWith('#'))
            {
                int level = trimmed.TakeWhile(c => c == '#').Count();
                var heading = new Paragraph
                {
                    Margin = new Thickness(0, level <= 2 ? 14 : 10, 0, 4),
                    FontSize = level <= 1 ? 20 : level == 2 ? 17 : 15,
                    FontWeight = FontWeights.SemiBold
                };
                AddInlines(heading, trimmed[level..].Trim());
                target.Blocks.Add(heading);
                continue;
            }

            if (trimmed.StartsWith('|'))
            {
                // Ligne de séparation |---|---| : ignorée ; les autres lignes sont alignées en colonnes lisibles.
                if (trimmed.Replace("|", string.Empty).Replace("-", string.Empty).Replace(":", string.Empty).Trim().Length == 0)
                    continue;
                string[] cells = trimmed.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                var row = new Paragraph { Margin = new Thickness(0, 1, 0, 1), FontFamily = new FontFamily("Cascadia Mono, Consolas") , FontSize = 12.5 };
                AddInlines(row, string.Join("  │  ", cells));
                target.Blocks.Add(row);
                continue;
            }

            bool bullet = trimmed.StartsWith("- ") || trimmed.StartsWith("* ") || trimmed.StartsWith("• ");
            bool numbered = !bullet && trimmed.Length > 2 && char.IsDigit(trimmed[0]) && (trimmed.IndexOf(". ", StringComparison.Ordinal) is > 0 and < 4);
            var paragraph = new Paragraph { Margin = new Thickness(bullet || numbered ? 14 : 0, 2, 0, 4), LineHeight = 22 };
            if (bullet)
            {
                paragraph.TextIndent = -12;
                paragraph.Inlines.Add(new Run { Text = "•  " });
                AddInlines(paragraph, trimmed[2..].Trim());
            }
            else
            {
                AddInlines(paragraph, trimmed);
            }
            target.Blocks.Add(paragraph);
        }
    }

    /// <summary>Gère **gras** et *italique* ; le reste est du texte brut.</summary>
    private static void AddInlines(Paragraph paragraph, string text)
    {
        int i = 0;
        while (i < text.Length)
        {
            int bold = text.IndexOf("**", i, StringComparison.Ordinal);
            if (bold < 0)
            {
                paragraph.Inlines.Add(new Run { Text = text[i..] });
                return;
            }
            int end = text.IndexOf("**", bold + 2, StringComparison.Ordinal);
            if (end < 0)
            {
                paragraph.Inlines.Add(new Run { Text = text[i..].Replace("**", string.Empty) });
                return;
            }
            if (bold > i) paragraph.Inlines.Add(new Run { Text = text[i..bold] });
            var strong = new Bold();
            strong.Inlines.Add(new Run { Text = text[(bold + 2)..end] });
            paragraph.Inlines.Add(strong);
            i = end + 2;
        }
    }
}
