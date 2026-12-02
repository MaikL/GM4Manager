using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;

namespace GM4ManagerWPF.ViewModels
{
    /// <summary>
    /// A folder in the explorer tree. Subfolders are loaded when the node is expanded.
    /// </summary>
    public partial class DirectoryNodeViewModel : ObservableObject
    {
        /// <summary>Dummy child so the tree shows an expander before the subfolders are loaded.</summary>
        private static readonly DirectoryNodeViewModel Placeholder = new();

        private readonly Action<DirectoryNodeViewModel>? _onSelected;

        public string FullPath { get; }

        public string Name => Path.GetFileName(FullPath.TrimEnd(Path.DirectorySeparatorChar)) is { Length: > 0 } name
            ? name
            : FullPath;

        public ObservableCollection<DirectoryNodeViewModel> Children { get; } = [];

        [ObservableProperty]
        private bool isExpanded;

        [ObservableProperty]
        private bool isSelected;

        public DirectoryNodeViewModel(string fullPath, Action<DirectoryNodeViewModel> onSelected)
        {
            FullPath = fullPath;
            _onSelected = onSelected;
            Children.Add(Placeholder);
        }

        private DirectoryNodeViewModel()
        {
            FullPath = string.Empty;
        }

        private bool HasPlaceholder => Children.Count == 1 && ReferenceEquals(Children[0], Placeholder);

        partial void OnIsExpandedChanged(bool value)
        {
            if (value)
            {
                if (HasPlaceholder)
                {
                    LoadChildren();
                }
            }
            else
            {
                // Reload on the next expand so the tree shows folders created in the meantime.
                Children.Clear();
                Children.Add(Placeholder);
            }
        }

        partial void OnIsSelectedChanged(bool value)
        {
            if (value)
            {
                _onSelected?.Invoke(this);
            }
        }

        /// <summary>Reloads the subfolders and expands the node.</summary>
        public void Refresh()
        {
            LoadChildren();
            IsExpanded = true;
        }

        private void LoadChildren()
        {
            Children.Clear();
            try
            {
                foreach (var dir in new DirectoryInfo(FullPath).EnumerateDirectories())
                {
                    if ((dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                    {
                        Children.Add(new DirectoryNodeViewModel(dir.FullName, _onSelected!));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Debug.WriteLine($"Cannot list subfolders of {FullPath}: {ex.Message}");
            }
        }
    }
}
