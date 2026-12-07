using Carreer_manager.Development;

if (args.Length > 0 && DemoDatabaseCommand.Handles(args[0]))
    return await DemoDatabaseCommand.ExecuteAsync(args);

#if !DEBUG
Console.Error.WriteLine("Le seed des comptes de démonstration est désactivé hors configuration Debug.");
return 2;
#endif

if (args.Length > 0 && string.Equals(args[0], "--seed-premier-league", StringComparison.Ordinal))
    return PremierLeagueSeedCommand.Execute(args);

if (args.Length != 1 || !string.Equals(args[0], "--execute", StringComparison.Ordinal))
{
    Console.Error.WriteLine("Commandes : --init-demo, --verify, --create-elcholo, --reset-demo.");
    return 1;
}

Console.Error.WriteLine("--execute n'est plus pris en charge car il ciblait la base locale normale. Utilisez --init-demo pour créer une base isolée.");
return 2;
