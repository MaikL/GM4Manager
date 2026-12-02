using System.Windows.Controls;

namespace GM4ManagerWPF.Views
{
    public partial class ManagerUC : UserControl
    {
        public ManagerUC()
        {
            InitializeComponent();

            LvGroups.Loaded += (_, _) => ApplyColumnWidths();
            LvGroups.SizeChanged += (_, _) => ApplyColumnWidths();
        }

        /// <summary>GridView has no star sizing, so the column widths follow the list width here.</summary>
        private void ApplyColumnWidths()
        {
            if (LvGroups.View is GridView { Columns.Count: >= 2 } gridView)
            {
                double totalWidth = LvGroups.ActualWidth;
                gridView.Columns[0].Width = totalWidth * 0.59;
                gridView.Columns[1].Width = totalWidth * 0.39;
            }
        }
    }
}
