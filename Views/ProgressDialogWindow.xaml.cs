using System.Windows;

namespace GM4ManagerWPF.Views
{
    /// <summary>
    /// Opened via IDialogService.ShowProgress with the main window as owner,
    /// so it is closed automatically together with the main window.
    /// </summary>
    public partial class ProgressDialogWindow : Window
    {
        public ProgressDialogWindow()
        {
            InitializeComponent();
        }
    }
}
