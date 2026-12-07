namespace Carreer_manager.Enums;

/// <summary>
/// Méthode utilisée pour obtenir la note globale d'une évaluation.
/// Valeurs persistées dans SQLite.
/// </summary>
public enum RatingMethod
{
    /// <summary>Moyenne pondérée des cinq critères (méthode par défaut).</summary>
    WeightedAverage = 0,

    /// <summary>Note globale saisie par l'évaluateur.</summary>
    Manual = 1
}
