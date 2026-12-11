using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace ContabilDesk.UI.Controls;

public partial class FileDropZone : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<FileDropZone, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<FileDropZone, string>(nameof(Description), string.Empty);

    public static readonly StyledProperty<string> ButtonTextProperty =
        AvaloniaProperty.Register<FileDropZone, string>(nameof(ButtonText), "Selecionar arquivos");

    public static readonly StyledProperty<ICommand?> SelectCommandProperty =
        AvaloniaProperty.Register<FileDropZone, ICommand?>(nameof(SelectCommand));

    public static readonly StyledProperty<ICommand?> DropCommandProperty =
        AvaloniaProperty.Register<FileDropZone, ICommand?>(nameof(DropCommand));

    public FileDropZone()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragEnterEvent, OnDragEnter);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string ButtonText
    {
        get => GetValue(ButtonTextProperty);
        set => SetValue(ButtonTextProperty, value);
    }

    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public ICommand? DropCommand
    {
        get => GetValue(DropCommandProperty);
        set => SetValue(DropCommandProperty, value);
    }

    public bool IsDragging => Frame.Classes.Contains("active");

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        SetDragging(HasFiles(e));
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = HasFiles(e);
        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        SetDragging(hasFiles);
        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        SetDragging(false);
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        SetDragging(false);
        var paths = LocalFilePaths(e);

        if (paths.Count > 0 && DropCommand?.CanExecute(paths) == true)
        {
            DropCommand.Execute(paths);
        }

        e.Handled = true;
    }

    private void SetDragging(bool isDragging) => Frame.Classes.Set("active", isDragging);

    private static bool HasFiles(DragEventArgs e) => e.DataTransfer.Contains(DataFormat.File);

    private static IReadOnlyList<string> LocalFilePaths(DragEventArgs e) =>
        (e.DataTransfer.TryGetFiles() ?? [])
            .OfType<IStorageFile>()
            .Select(file => file.TryGetLocalPath())
            .OfType<string>()
            .ToList();
}
