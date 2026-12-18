using Microsoft.Playwright;
using System.Text.Json;

// Captures Playwright semi-automatiques : on ne suppose aucun sélecteur HTML
// de la version Hyperplanning utilisée par la HELB. L'utilisateur clique
// dans l'interface et le programme enregistre les réponses JSON.

var promotions = new[] { "IODA B1", "IODA B2", "IODA B3" };
var output = Path.GetFullPath("hyperplanning-data");
Directory.CreateDirectory(output);

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync(
    new BrowserTypeLaunchOptions { Headless = false });
var page = await browser.NewPageAsync();

TaskCompletionSource<JsonElement>? active = null;
int expectedWeek = 0;
object gate = new();

page.Response += async (_, response) =>
{
    try
    {
        if (!string.Equals(response.Request.Method, "POST", StringComparison.OrdinalIgnoreCase))
            return;

        string body = await response.TextAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("nom", out var name) ||
            name.GetString() != "FonctionEmploiDuTemps")
            return;

        JsonElement data = root.GetProperty("donneesSec").GetProperty("donnees");
        var weeks = data.GetProperty("ListeCours").EnumerateArray()
            .Concat(data.GetProperty("ListeAnnulationsCours").EnumerateArray())
            .Select(x => x.GetProperty("G").GetInt32()).Distinct().ToArray();

        lock (gate)
        {
            // Évite d'enregistrer par erreur la réponse d'une autre semaine.
            if (weeks.Length > 0 && weeks.Any(w => w != expectedWeek))
                return;

            active?.TrySetResult(data.Clone());
        }
    }
    catch (JsonException) { /* Les autres réponses HTTP ne sont pas du JSON. */ }
    catch (Exception ex) { Console.WriteLine($"Réponse ignorée : {ex.Message}"); }
};

await page.GotoAsync("https://planning.helb-prigogine.be/2026-2027/invite");
Console.WriteLine("Navigateur ouvert. Ne ferme pas la fenêtre Playwright.");
Console.WriteLine("Chaque promotion : sélectionne la promotion dans le site, puis suis les invites.");
Console.WriteLine("Si une semaine ne génère pas de réponse, elle sera NON IMPORTÉE (statut indisponible).\n");

foreach (string promotion in promotions)
{
    Console.WriteLine($"\nSélectionne {promotion} et LAISSE LE DEUXIÈME MENU GROUPE VIDE, puis appuie sur Entrée.");
    Console.ReadLine();

    // Pour le premier semestre observé : semaines 1 à 14.
    for (int week = 1; week <= 14; week++)
    {
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            expectedWeek = week;
            active = tcs;
        }

        Console.WriteLine($"{promotion} / semaine {week} : clique sur la semaine {week} dans Hyperplanning, puis Entrée.");
        Console.ReadLine();

        if (await Task.WhenAny(tcs.Task, Task.Delay(10000)) != tcs.Task)
        {
            Console.WriteLine("  Aucune réponse EmploiDuTemps reçue : semaine non enregistrée.");
            lock (gate) active = null;
            continue;
        }

        JsonElement data = await tcs.Task;
        lock (gate) active = null;

        var capture = new
        {
            promotion,
            week,
            capturedAtUtc = DateTime.UtcNow,
            data
        };

        string filename = $"{promotion.Replace(' ', '_')}_S{week:00}.json";
        string path = Path.Combine(output, filename);
        await File.WriteAllTextAsync(path,
            JsonSerializer.Serialize(capture, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"  OK : {path}");
    }
}

Console.WriteLine("Capture terminée. Vérifie les semaines manquantes avant les décisions de compatibilité.");
