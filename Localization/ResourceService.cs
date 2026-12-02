using GM4ManagerWPF.Properties;
using System.ComponentModel;

namespace GM4ManagerWPF.Localization
{
    /// <summary>
    /// Indexer over the localized resources for XAML bindings (Res[key]).
    /// Raising PropertyChanged with an empty name refreshes all bindings after a language change.
    /// </summary>
    public sealed class ResourceService : INotifyPropertyChanged
    {
        public static ResourceService Instance { get; } = new();

        private ResourceService() { }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string this[string key] => Resources.ResourceManager.GetString(key) ?? $"!{key}!";

        public void RaiseLanguageChanged()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }
    }
}
