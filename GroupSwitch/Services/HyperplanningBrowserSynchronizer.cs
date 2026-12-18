using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GroupSwitch.Api.Hyperplanning;
using GroupSwitch.Business.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace GroupSwitch.Api.Services;

/// <summary>
/// Lit UNIQUEMENT la vue publique « Promotions » via Chromium/Playwright :
/// le navigateur gère lui-même le protocole de session Hyperplanning.
/// Ne construit jamais de requête POST propriétaire à partir d'un jeton copié.
/// </summary>
public sealed class HyperplanningBrowserSynchronizer
{
    private readonly IHyperplanningImportService _import;
    private readonly HyperplanningBrowserOptions _options;
    private readonly ILogger<HyperplanningBrowserSynchronizer> _logger;

    public HyperplanningBrowserSynchronizer(
        IHyperplanningImportService import,
        IOptions<HyperplanningBrowserOptions> options,
        ILogger<HyperplanningBrowserSynchronizer> logger)
    {
        _import = import;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RunAsync(
        HyperplanningSyncRequest request,
        Action<HyperplanningSyncProgress> report,
        CancellationToken cancellationToken)
    {
        // Garde-fou contre une URL externe et contre une interrogation abusive du site.
        if (!Uri.TryCreate(_options.Url, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps ||
            url.Host != "planning.helb-prigogine.be" ||
            !url.AbsolutePath.Equals("/2026-2027/invite", StringComparison.Ordinal))
            throw new InvalidOperationException("The configured Hyperplanning URL is not allowed.");

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            Headless = _options.Headless
        });

        foreach (var promotion in request.Promotions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Nouveau contexte = pas de filtre de groupe conservé de la promotion précédente.
            await using var context = await browser.NewContextAsync(new()
            {
                Locale = "fr-BE",
                ViewportSize = new ViewportSize { Width = 1745, Height = 850 }
            });
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(10000);

            var gate = new object();
            TaskCompletionSource<bool>? waitingForPromotion = null;
            TaskCompletionSource<string>? waitingForWeek = null;
            int expectedWeek = 0;

            // L'évènement est déclenché par la navigation ; aucune URL privée n'est devinée.
            page.Response += async (_, response) =>
            {
                try
                {
                    if (!string.Equals(response.Request.Method, "POST", StringComparison.OrdinalIgnoreCase) ||
                        response.Status != 200)
                        return;

                    var body = await response.TextAsync();
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    if (!root.TryGetProperty("nom", out var nom) ||
                        !root.TryGetProperty("donneesSec", out var envelope) ||
                        !envelope.TryGetProperty("donnees", out var data))
                        return;

                    var fonction = nom.GetString();
                    if (fonction == "FonctionDomaineDePresence")
                    {
                        if (IsPromotionDomain(data, promotion))
                        {
                            TaskCompletionSource<bool>? pending;
                            lock (gate) pending = waitingForPromotion;
                            pending?.TrySetResult(true);
                        }
                    }
                    else if (fonction == "FonctionEmploiDuTemps")
                    {
                        TaskCompletionSource<string>? pending;
                        int week;
                        lock (gate)
                        {
                            pending = waitingForWeek;
                            week = expectedWeek;
                        }
                        if (pending != null && HasOnlyExpectedWeek(data, week))
                            pending.TrySetResult(body);
                    }
                }
                catch (JsonException) { /* Hyperplanning renvoie aussi d'autres types de réponses. */ }
                catch (Exception ex)
                {
                    _logger.LogDebug("Ignored Hyperplanning response: {Message}", ex.Message);
                }
            };

            var domainReady = NewCompletion<bool>();
            lock (gate) waitingForPromotion = domainReady;
            await page.GotoAsync(_options.Url, new()
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 45000
            });
            await page.WaitForTimeoutAsync(1000);

            try
            {
                await SelectPromotionAsync(page, promotion);
                await domainReady.Task.WaitAsync(TimeSpan.FromSeconds(
                    _options.ResponseTimeoutSeconds), cancellationToken);
            }
            catch (Exception ex) when (ex is System.TimeoutException or PlaywrightException)
            {
                // Aucun import ne doit être attribué à une promotion non vérifiée.
                report(new(promotion, 0, false, 0,
                    "Hyperplanning did not confirm the selected promotion. " + ex.Message));
                _logger.LogWarning(ex, "Unverified promotion: {Promotion}", promotion);
                continue;
            }
            finally
            {
                lock (gate) waitingForPromotion = null;
            }

            for (int week = request.FromWeek; week <= request.ToWeek; week++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var pending = NewCompletion<string>();
                lock (gate)
                {
                    waitingForWeek = pending;
                    expectedWeek = week;
                }

                try
                {
                    await SelectWeekAsync(page, week);
                    // Ne jamais importer un JSON sans cours (la semaine ne peut
                    // pas être prouvée avec le champ G dans ce cas).
                    var json = await pending.Task.WaitAsync(
                        TimeSpan.FromSeconds(_options.ResponseTimeoutSeconds), cancellationToken);
                    int count = await _import.ImportAsync(
                        promotion, week, json, confirmEmptyWeek: false, cancellationToken);
                    report(new(promotion, week, true, count, "Import completed successfully"));
                }
                catch (Exception ex) when (ex is System.TimeoutException or PlaywrightException or
                    InvalidOperationException or ArgumentException or JsonException)
                {
                    report(new(promotion, week, false, 0, ex.Message));
                    _logger.LogWarning(ex, "Week not imported: {Promotion} W{Week}", promotion, week);
                }
                finally
                {
                    lock (gate) waitingForWeek = null;
                }
                await Task.Delay(Math.Max(300, _options.DelayBetweenWeeksMilliseconds), cancellationToken);
            }
        }
    }

    private static TaskCompletionSource<T> NewCompletion<T>() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static bool IsPromotionDomain(JsonElement data, string expectedPromotion)
    {
        if (!data.TryGetProperty("listeRessources", out var r) ||
            !r.TryGetProperty("V", out var values) ||
            values.ValueKind != JsonValueKind.Array)
            return false;

        return values.EnumerateArray().Any(v =>
            v.TryGetProperty("L", out var label) &&
            label.ValueKind == JsonValueKind.String &&
            label.GetString() == expectedPromotion);
    }

    private static bool HasOnlyExpectedWeek(JsonElement data, int expectedWeek)
    {
        if (!data.TryGetProperty("ListeCours", out var courses) ||
            courses.ValueKind != JsonValueKind.Array ||
            !data.TryGetProperty("ListeAnnulationsCours", out var cancelled) ||
            cancelled.ValueKind != JsonValueKind.Array)
            return false;

        var events = courses.EnumerateArray().Concat(cancelled.EnumerateArray()).ToArray();
        return events.Length > 0 && events.All(e =>
            e.TryGetProperty("G", out var g) && g.ValueKind == JsonValueKind.Number &&
            g.GetInt32() == expectedWeek);
    }

    private async Task SelectPromotionAsync(IPage page, string promotion)
    {
        await page.Locator(".ocb_cont").First.ClickAsync();

        await page.Locator(".ocb_bouton").First.ClickAsync();

        await page.GetByRole(AriaRole.Option, new()
        {
            Name = promotion,
            Exact = true
        }).ClickAsync();
    }

    private async Task SelectWeekAsync(IPage page, int week)
    {
        if (week < 1 || week > 55)
        {
            throw new ArgumentException(
                $"Week {week} is invalid.");
        }

        var weekList = page.GetByRole(AriaRole.Listbox, new()
        {
            Name = "Pour sélectionner la semaine"
        });

        await weekList.ClickAsync(new()
        {
            Timeout = 10000
        });

        var weekOption = page.GetByRole(AriaRole.Option, new()
        {
            NameRegex = new Regex(
                $@"^Semaine\s+{week}\b",
                RegexOptions.IgnoreCase)
        });

        await weekOption.ClickAsync(new()
        {
            Timeout = 10000
        });
    }
}
