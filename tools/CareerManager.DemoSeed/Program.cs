using Carreer_manager.Development;

#if !DEBUG
Console.Error.WriteLine("Le seed des comptes de démonstration est désactivé hors configuration Debug.");
return 2;
#endif

if (args.Length > 0 && string.Equals(args[0], "--seed-premier-league", StringComparison.Ordinal))
    return PremierLeagueSeedCommand.Execute(args);

if (args.Length != 1 || !string.Equals(args[0], "--execute", StringComparison.Ordinal))
{
    Console.Error.WriteLine("Aucune action effectuée. Relancez explicitement avec --execute.");
    return 1;
}

try
{
    DemoAccountSeedReport result = await new DemoAccountSeedRunner().RunFromEnvironmentAsync();
    Console.WriteLine($"Seed terminé. Créés : {result.Created}; déjà présents et vérifiés : {result.AlreadyPresent}.");
    Console.WriteLine("Aucun club ni permission globale n’a été attribué.");
    return 0;
}
catch (Exception ex)
{
    // Ne jamais imprimer la variable de mot de passe ni le hash.
    Console.Error.WriteLine($"Seed interrompu : {ex.Message}");
    return 1;
}
