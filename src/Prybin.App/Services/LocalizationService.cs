using System.Globalization;
using System.Resources;

namespace Prybin.App.Services;

public static class LocalizationService
{
    private static readonly ResourceManager Manager =
        new("Prybin.App.Resources.Strings", typeof(LocalizationService).Assembly);

    private static readonly CultureInfo InitialSystemCulture = CultureInfo.CurrentUICulture;

    public static CultureInfo ActiveCulture { get; private set; } = InitialSystemCulture;

    public static void SetLanguage(string languageSetting)
    {
        ActiveCulture = languageSetting switch
        {
            "tr" => CultureInfo.GetCultureInfo("tr-TR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => InitialSystemCulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase)
                ? CultureInfo.GetCultureInfo("tr-TR")
                : CultureInfo.GetCultureInfo("en-US")
        };

        CultureInfo.CurrentUICulture = ActiveCulture;
    }

    public static string Get(string key)
        => Manager.GetString(key, ActiveCulture) ?? key;
}
