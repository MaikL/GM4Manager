using GM4ManagerWPF.ViewModels;
using System.Windows;

namespace GM4ManagerWPF.Views
{
    /// <summary>
    /// AD search dialog. Opened via IDialogService.ShowUserSearch, which reads the result from the view model.
    /// </summary>
    public partial class AdUserSearchWindow : Window
    {
        public AdUserSearchWindow()
        {
            InitializeComponent();
        }

        private void OnSelectClick(object sender, RoutedEventArgs e) => CloseIfSelected();

        private void OnResultDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => CloseIfSelected();

        private void CloseIfSelected()
        {
            if (DataContext is AdUserSearchWindowViewModel { SelectedResult: not null })
            {
                DialogResult = true;
            }
        }
    }
}
