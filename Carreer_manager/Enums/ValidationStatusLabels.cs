namespace Carreer_manager.Enums;

/// <summary>Libellés français des statuts de validation affichés dans l'interface.</summary>
public static class ValidationStatusLabels
{
    public static string Label(this ValidationStatus status) => status switch
    {
        ValidationStatus.PendingVerification => "En attente de vérification",
        ValidationStatus.Verified => "Vérifié",
        ValidationStatus.Rejected => "Rejeté",
        ValidationStatus.Archived => "Archivé",
        _ => status.ToString()
    };
}
