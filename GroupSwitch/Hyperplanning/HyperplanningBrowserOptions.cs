namespace GroupSwitch.Api.Hyperplanning;

public sealed class HyperplanningBrowserOptions
{
    // URL publique, fixe et contrôlée côté serveur : jamais fournie par Swagger.
    public string Url { get; set; } =
        "https://planning.helb-prigogine.be/2026-2027/invite";

    // Pour le premier essai, false permet de voir le navigateur s'ouvrir.
    public bool Headless { get; set; } = false;

    public int ResponseTimeoutSeconds { get; set; } = 18;
    public int DelayBetweenWeeksMilliseconds { get; set; } = 600;

    // Optionnels : les sélecteurs Hyperplanning ne sont PAS encore confirmés.
    // Pour les déterminer : pwsh bin/Debug/net8.0/playwright.ps1 codegen <URL>
    public string? PromotionDropdownSelector { get; set; }
    public string? PromotionOptionSelectorTemplate { get; set; }
    public string? WeekSelectorTemplate { get; set; }
}
