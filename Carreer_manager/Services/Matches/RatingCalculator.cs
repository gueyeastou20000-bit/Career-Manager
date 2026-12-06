using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Méthode de calcul de la note globale.
/// Par défaut : moyenne pondérée des cinq critères (20 % chacun), arrondie au dixième.
/// Les notes vont de 0 à 10 par pas de 0,5 ; la note globale calculée est au dixième.
/// </summary>
public sealed class RatingCalculator
{
    public const double Min = 0;
    public const double Max = 10;
    public const double Step = 0.5;

    public RatingCalculator(
        double technical = 0.2,
        double tactical = 0.2,
        double physical = 0.2,
        double mental = 0.2,
        double collective = 0.2)
    {
        double[] weights = { technical, tactical, physical, mental, collective };
        if (weights.Any(w => w < 0) || Math.Abs(weights.Sum() - 1.0) > 0.0001)
            throw new ArgumentException("Les pondérations doivent être positives et totaliser 1.");
        (TechnicalWeight, TacticalWeight, PhysicalWeight, MentalWeight, CollectiveWeight) =
            (technical, tactical, physical, mental, collective);
    }

    public double TechnicalWeight { get; }
    public double TacticalWeight { get; }
    public double PhysicalWeight { get; }
    public double MentalWeight { get; }
    public double CollectiveWeight { get; }

    public string Description =>
        $"Moyenne pondérée : technique {TechnicalWeight:P0}, tactique {TacticalWeight:P0}, " +
        $"physique {PhysicalWeight:P0}, mental {MentalWeight:P0}, collectif {CollectiveWeight:P0}.";

    public double ComputeOverall(PlayerMatchRating r) => ComputeOverall(r.Technical, r.Tactical, r.Physical, r.Mental, r.Collective);

    public double ComputeOverall(double technical, double tactical, double physical, double mental, double collective) =>
        Math.Round(
            technical * TechnicalWeight + tactical * TacticalWeight + physical * PhysicalWeight +
            mental * MentalWeight + collective * CollectiveWeight,
            1,
            MidpointRounding.AwayFromZero);

    /// <summary>Applique la méthode choisie : calcule la note globale si elle n'est pas manuelle.</summary>
    public void Apply(PlayerMatchRating rating)
    {
        if (rating.OverallMethod == RatingMethod.WeightedAverage)
            rating.Overall = ComputeOverall(rating);
    }

    public static List<string> Validate(PlayerMatchRating r)
    {
        var errors = new List<string>();
        foreach (var (value, label) in new[]
        {
            (r.Technical, "Technique"), (r.Tactical, "Tactique"), (r.Physical, "Physique"),
            (r.Mental, "Mental"), (r.Collective, "Collectif")
        })
        {
            if (double.IsNaN(value) || value is < Min or > Max)
                errors.Add($"{label} : la note doit être comprise entre {Min} et {Max}.");
            else if (Math.Abs(value / Step - Math.Round(value / Step)) > 0.0001)
                errors.Add($"{label} : la note doit être un multiple de {Step}.");
        }

        if (!Enum.IsDefined(r.OverallMethod)) errors.Add("Méthode de note globale inconnue.");
        if (double.IsNaN(r.Overall) || r.Overall is < Min or > Max)
            errors.Add($"La note globale doit être comprise entre {Min} et {Max}.");
        if (r.Comment.Length > 2000) errors.Add("Le commentaire dépasse 2000 caractères.");
        if (r.Observations.Length > 4000) errors.Add("Les observations dépassent 4000 caractères.");
        return errors;
    }
}
