using GM4ManagerWPF.Localization;
using System.Globalization;

namespace GM4ManagerWPF.Services
{
    public static class LanguageService
    {
        /// <summary>
        /// Switches the UI language, saves it and refreshes all bound texts.
        /// </summary>
        public static void ChangeLanguage(string cultureCode)
        {
            ApplyCulture(new CultureInfo(cultureCode));
            AppSettingsManager.SetLanguage(cultureCode);
            ResourceService.Instance.RaiseLanguageChanged();
        }

        /// <summary>
        /// Sets the culture for the UI thread and as default for new threads,
        /// so texts created in background tasks use the same language.
        /// </summary>
        internal static void ApplyCulture(CultureInfo culture)
        {
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
    }
}
