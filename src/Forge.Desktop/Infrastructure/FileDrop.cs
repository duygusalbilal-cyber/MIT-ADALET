using System.Windows;
using System.Windows.Input;

namespace Forge.Desktop.Infrastructure;

/// <summary>Sürükle-bırak: bırakılan dosya/klasör yollarını bir komuta iletir (code-behind gerektirmez).</summary>
public static class FileDrop
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(FileDrop), new PropertyMetadata(null, OnChanged));

    public static ICommand? GetCommand(DependencyObject o) => (ICommand?)o.GetValue(CommandProperty);
    public static void SetCommand(DependencyObject o, ICommand? v) => o.SetValue(CommandProperty, v);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement el) return;
        el.AllowDrop = true;
        el.DragOver -= OnDragOver;
        el.Drop -= OnDrop;
        el.DragOver += OnDragOver;
        el.Drop += OnDrop;
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private static void OnDrop(object sender, DragEventArgs e)
    {
        if (sender is DependencyObject d && e.Data.GetData(DataFormats.FileDrop) is string[] files && GetCommand(d) is { } cmd && cmd.CanExecute(files))
            cmd.Execute(files);
    }
}
