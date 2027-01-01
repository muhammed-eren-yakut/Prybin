using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Prybin.App.Services;
using Prybin.App.ViewModels;

namespace Prybin.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HasScanned))
        {
            if (_viewModel.HasScanned)
            {
                if (Width < 700) Width = 740;
                if (Height < 540) Height = 580;
            }
            else
            {
                Width = 440;
                Height = 340;
            }
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_viewModel.MinimizeToTray && !App.IsExplicitExit)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
        if (!App.IsExplicitExit && Application.Current is App app)
        {
            app.RequestExit();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        base.OnClosed(e);
    }

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = e.Data.GetDataPresent(DataFormats.FileDrop);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        var hasFiles = e.Data.GetDataPresent(DataFormats.FileDrop);
        _viewModel.IsDragOver = hasFiles;
        e.Effects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;
        try
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                await _viewModel.ScanFilesAsync(files);
            }
        }
        catch (Exception ex)
        {
            _viewModel.ReportExternalError(ex.Message);
        }
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideInteractiveControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: MediaItemViewModel item })
        {
            if (e.ClickCount >= 2 && item.HasPreview)
            {
                _viewModel.OpenPreviewCommand.Execute(item);
                e.Handled = true;
            }
            else if (e.ClickCount == 1)
            {
                item.ToggleSelectionCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private static bool IsInsideInteractiveControl(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is CheckBox or Button)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void SettingsBackdrop_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.CloseSettingsCommand.Execute(null);
    }

    private void LightboxBackdrop_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.ClosePreviewCommand.Execute(null);
    }

    private void ModalCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_viewModel.IsPreviewOpen)
            {
                _viewModel.ClosePreviewCommand.Execute(null);
                e.Handled = true;
            }
            else if (_viewModel.IsSettingsOpen)
            {
                _viewModel.CloseSettingsCommand.Execute(null);
                e.Handled = true;
            }
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.O && !_viewModel.IsBusy)
            {
                BrowseFiles_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.A && _viewModel.HasScanned && Keyboard.FocusedElement is not TextBox)
            {
                _viewModel.SelectAllCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && _viewModel.ExtractSelectedCommand.CanExecute(null))
            {
                _viewModel.ExtractSelectedCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private async void BrowseFiles_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = LocalizationService.Get("BrowseDialogFilter")
            };

            if (dialog.ShowDialog(this) == true && dialog.FileNames.Length > 0)
            {
                await _viewModel.ScanFilesAsync(dialog.FileNames);
            }
        }
        catch (Exception ex)
        {
            _viewModel.ReportExternalError(ex.Message);
        }
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.OutputDirectory = dialog.FolderName;
        }
    }

    private void PickFixedFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.FixedOutputDirectory = dialog.FolderName;
        }
    }
}
