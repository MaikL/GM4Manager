using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GM4ManagerWPF.Interfaces;
using GM4ManagerWPF.Localization;
using GM4ManagerWPF.Models;
using GM4ManagerWPF.Properties;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace GM4ManagerWPF.ViewModels
{
    public partial class AdUserSearchWindowViewModel : ObservableObject
    {
        private readonly IActiveDirectoryService _adService;
        private readonly IDialogService _dialogService;
        private readonly ICursorService _cursorService;

        public AdUserSearchWindowViewModel(IActiveDirectoryService adService, IDialogService dialogService,
            ICursorService cursorService, bool enableAdminOption)
        {
            _adService = adService;
            _dialogService = dialogService;
            _cursorService = cursorService;
            IsAdminOptionEnabled = enableAdminOption;
        }

        public static ResourceService Res => ResourceService.Instance;

        public bool IsAdminOptionEnabled { get; }

        public ObservableCollection<LdapSearchResult> SearchResults { get; } = [];

        [ObservableProperty]
        private string searchTerm = string.Empty;

        [ObservableProperty]
        private LdapSearchResult? selectedResult;

        /// <summary>Add the account and also grant it the right to manage the group members.</summary>
        [ObservableProperty]
        private bool asAdmin;

        [RelayCommand]
        private void Search()
        {
            string term = SearchTerm.Trim();
            if (term.Length == 0)
            {
                return;
            }

            _cursorService.SetBusyCursor();
            try
            {
                SearchResults.Clear();
                foreach (var result in _adService.Search(term))
                {
                    SearchResults.Add(result);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AD search for '{term}' failed: {ex}");
                _dialogService.ShowError($"{Resources.txtErrorOnLoad}: {ex.Message}");
            }
            finally
            {
                _cursorService.ResetCursor();
            }
        }
    }
}
