namespace Carreer_manager.Services.Matches;

/// <summary>Type de fichier CSV accepté (détecté d'après les colonnes de l'en-tête).</summary>
public enum CsvImportKind
{
    /// <summary>Un match par ligne (colonnes homeClub, awayClub, kickoff…).</summary>
    Matches = 0,

    /// <summary>Une performance de joueur par ligne (colonnes matchId, player, minutes…).</summary>
    Performances = 1,

    /// <summary>Un événement par ligne (colonnes matchId, minute, type…).</summary>
    Events = 2
}

/// <summary>
/// Interface publique d'import de données de match (JSON ou CSV).
/// L'import se fait en deux temps : validation complète sans écriture, puis écriture
/// atomique (tout ou rien). Les références (compétition, clubs, joueurs) sont résolues
/// par identifiant ou par nom exact via les interfaces des autres modules.
/// </summary>
public interface IMatchImportService
{
    /// <summary>Taille maximale acceptée pour un fichier, en caractères.</summary>
    int MaxContentLength { get; }

    /// <summary>Analyse et valide le contenu sans rien écrire.</summary>
    MatchImportReport Validate(string content, MatchImportFormat format);

    /// <summary>
    /// Valide puis, si aucune erreur n'est trouvée, écrit l'ensemble dans une transaction unique.
    /// En cas d'erreur, rien n'est écrit et le rapport détaille les anomalies.
    /// </summary>
    MatchImportReport Import(string content, MatchImportFormat format);

    /// <summary>Exemple de document JSON.</summary>
    string JsonTemplate { get; }

    /// <summary>Exemple de fichier CSV pour le type demandé.</summary>
    string GetCsvTemplate(CsvImportKind kind);
}
