// =====================================================================
//  MaouSama.Lab : le laboratoire du Roi Démon, hors de Unity.
//
//    dotnet run -c Release --project MaouSama.Lab -- balance      équilibrage : bots contre le boss à règles
//    dotnet run -c Release --project MaouSama.Lab -- train        entraîne le cerveau de base et l'exporte dans Unity
//    dotnet run -c Release --project MaouSama.Lab -- adapt        le boss s'adapte-t-il ? (cycles contre chaque style)
//    dotnet run -c Release --project MaouSama.Lab -- all          tout, dans l'ordre
// =====================================================================

using System.Diagnostics;
using MaouSama.Core;

Console.OutputEncoding = System.Text.Encoding.UTF8;
string command = args.Length > 0 ? args[0].ToLowerInvariant() : "all";
int fights = args.Length > 1 && int.TryParse(args[1], out int n) ? n : 0;

var clock = Stopwatch.StartNew();
switch (command)
{
    case "balance":
        Lab.Balance(fights > 0 ? fights : 200);
        break;
    case "train":
        Lab.TrainBase(fights > 0 ? fights : 120);
        break;
    case "adapt":
        Lab.Adapt(fights > 0 ? fights : 30);
        break;
    case "all":
        Lab.Balance(200);
        Lab.TrainBase(120);
        Lab.Adapt(30);
        break;
    default:
        Console.WriteLine("Commandes : balance | train | adapt | all  [nombre de combats]");
        return 1;
}
Console.WriteLine($"\n(terminé en {clock.Elapsed.TotalSeconds:0.0} s)");
return 0;
