using System.Text.Json;

namespace GroupSwitch.Business.Hyperplanning
{
    public class HyperplanningParser
    {
        public List<ParsedHyperplanningEvent> Parse(string json, int expectedWeek, string expectedPromotion)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            JsonElement data;

            if (root.TryGetProperty("data", out var capturedData))
            {
                if (!root.TryGetProperty("promotion", out var declaredPromotion) ||
                    declaredPromotion.GetString() != expectedPromotion ||
                    !root.TryGetProperty("week", out var declaredWeek) ||
                    declaredWeek.GetInt32() != expectedWeek)
                    throw new InvalidOperationException("The file does not match the requested promotion/week.");
                // Fichier produit par le programme Playwright.
                data = capturedData;
            }
            else
            {
                // Réponse Hyperplanning complète, enregistrée manuellement.
                if (!root.TryGetProperty("nom", out var functionName) ||
                    functionName.GetString() != "FonctionEmploiDuTemps")
                    throw new InvalidOperationException("The JSON does not contain FonctionEmploiDuTemps.");

                data = root.GetProperty("donneesSec").GetProperty("donnees");
            }

            var result = new List<ParsedHyperplanningEvent>();
            ReadEvents(data, "ListeCours", "listeC", false, expectedWeek, expectedPromotion, result);
            ReadEvents(data, "ListeAnnulationsCours", "listeContenus", true, expectedWeek, expectedPromotion, result);
            return result;
        }

        private static void ReadEvents(
            JsonElement data, string listName, string contentsName, bool cancelled,
            int expectedWeek, string expectedPromotion, List<ParsedHyperplanningEvent> result)
        {
            if (!data.TryGetProperty(listName, out var items) || items.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException($"Property {listName} is missing from the JSON.");

            foreach (var item in items.EnumerateArray())
            {
                int week = item.GetProperty("G").GetInt32();
                if (week != expectedWeek)
                    throw new InvalidOperationException(
                        $"The response contains week {week}, but week {expectedWeek} was expected.");

                var (start, end) = HyperplanningDateConverter.Convert(
                    week, item.GetProperty("p").GetInt32(), item.GetProperty("d").GetInt32());

                var contents = item.GetProperty(contentsName);
                // Un libellé peut être numérique (1..4) ou alphabétique (A, B).
                var allowedGroups = expectedPromotion switch
                {
                    "IODA B1" => new[] { "1", "2", "3", "4", "A", "B" },
                    "IODA B2" or "IODA B3" => new[] { "1", "2" },
                    _ => throw new InvalidOperationException(
                        $"Unknown Hyperplanning promotion: {expectedPromotion}")
                };

                var groups = GetLabels(contents, 14)
                    .Select(g => g.Trim().ToUpperInvariant())
                    .Where(g => g.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var label in groups)
                {
                    if (!allowedGroups.Contains(label, StringComparer.OrdinalIgnoreCase))
                    {
                        var course = GetLabels(contents, 0).FirstOrDefault() ?? "Unknown course";
                        throw new InvalidOperationException(
                            $"Group '{label}' is not allowed for {expectedPromotion}, " +
                            $"week {week}, course '{course}'.");
                    }
                }

                // Aucun groupe explicite = cours sans étiquette de groupe.
                // L'importateur décide comment répliquer les cours communs.
                string?[] groupOptions = groups.Count == 0
                    ? new string?[] { null }
                    : groups.Select(g => (string?)g).ToArray();

                foreach (var groupLabel in groupOptions)
                {
                    var motif = cancelled ? ReadOptionalString(item, "motif") : null;
                    var comment = cancelled ? ReadOptionalString(item, "commentaire") : null;

                    result.Add(new ParsedHyperplanningEvent
                    {
                        ExternalId = item.GetProperty("N").GetString() ?? throw new InvalidOperationException("Course ID is missing."),
                        Week = week,
                        GroupLabel = groupLabel,
                        Subject = GetLabels(contents, 0).FirstOrDefault() ?? "Unnamed course",
                        Teachers = Join(GetLabels(contents, 1)),
                        Rooms = Join(GetLabels(contents, 3)),
                        Start = start,
                        End = end,
                        IsCancelled = cancelled,
                        CancellationReason = cancelled
                            ? string.Join(" - ", new[] { motif, comment }.Where(s => !string.IsNullOrWhiteSpace(s)))
                            : null
                    });
                }
            }
        }

        private static string? Join(List<string> values) =>
            values.Count == 0 ? null : string.Join(", ", values);

        private static string? ReadOptionalString(JsonElement obj, string key) =>
            obj.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        private static List<string> GetLabels(JsonElement contents, int kind)
        {
            var labels = new List<string>();
            if (contents.ValueKind != JsonValueKind.Array)
                return labels;

            foreach (var entry in contents.EnumerateArray())
            {
                if (!entry.TryGetProperty("G", out var g) || g.GetInt32() != kind ||
                    !entry.TryGetProperty("C", out var c))
                    continue;

                if (c.ValueKind == JsonValueKind.Array)
                {
                    foreach (var value in c.EnumerateArray())
                        AddLabel(value, labels);
                }
                else
                {
                    AddLabel(c, labels);
                }
            }

            return labels;
        }

        private static void AddLabel(JsonElement value, List<string> labels)
        {
            if (value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("L", out var label) && label.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(label.GetString()))
            {
                labels.Add(label.GetString()!);
            }
        }
    }
}
