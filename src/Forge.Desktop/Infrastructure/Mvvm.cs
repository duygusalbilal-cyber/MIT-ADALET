using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forge.Core.Projects;
using Forge.Core.Unreal;

namespace Forge.Desktop.Infrastructure;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name!);
        return true;
    }

    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => execute(parameter);
}

/// <summary>Asenkron komut: çalışırken tekrar tetiklenmez, hataları kullanıcıya gösterir.</summary>
public sealed class AsyncCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    private bool _running;

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => !_running && (canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter)
    {
        _running = true;
        CommandManager.InvalidateRequerySuggested();
        try { await execute(parameter); }
        catch (OperationCanceledException) { AppServices.Instance.Status = Forge.Core.Domain.Loc.T("İptal edildi.", "Cancelled."); }
        catch (Exception ex) { AppServices.ShowError(ex); }
        finally
        {
            _running = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}

/// <summary>Arka plan iş parçacıklarından gelen log satırlarını toplu olarak arayüze aktarır.</summary>
public sealed class LogConsole
{
    private readonly ConcurrentQueue<string> _pending = new();
    private readonly DispatcherTimer _timer;
    public ObservableCollection<string> Lines { get; } = new();
    public int MaxLines { get; set; } = 4000;

    public LogConsole()
    {
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => Flush(), Application.Current.Dispatcher);
        _timer.Start();
    }

    public void Add(string line) => _pending.Enqueue(line);

    public void Clear()
    {
        while (_pending.TryDequeue(out _)) { }
        Lines.Clear();
    }

    private void Flush()
    {
        int n = 0;
        while (n < 2000 && _pending.TryDequeue(out var l)) { Lines.Add(l); n++; }
        while (Lines.Count > MaxLines) Lines.RemoveAt(0);
    }
}

public sealed class CheckStateToBrush : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        CheckState.Ready or StepStatus.Ready or FeatureStatus.Installed => new SolidColorBrush(Color.FromRgb(0x3D, 0xD6, 0x8C)),
        CheckState.Warning or StepStatus.Warning or FeatureStatus.Missing => new SolidColorBrush(Color.FromRgb(0xF5, 0xB8, 0x42)),
        CheckState.Error or StepStatus.Error or FeatureStatus.Broken or FeatureStatus.Incompatible => new SolidColorBrush(Color.FromRgb(0xF0, 0x55, 0x5A)),
        _ => new SolidColorBrush(Color.FromRgb(0x8A, 0x90, 0x9C)),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class CheckStateToText : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        CheckState.Ready or StepStatus.Ready => Forge.Core.Domain.Loc.T("Hazır", "Ready"),
        CheckState.Warning or StepStatus.Warning => Forge.Core.Domain.Loc.T("Uyarı", "Warning"),
        CheckState.Error or StepStatus.Error => Forge.Core.Domain.Loc.T("Hata", "Error"),
        _ => Forge.Core.Domain.Loc.T("Kontrol edilmedi", "Not checked"),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseBool : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b ? !b : false;
}

public sealed class NullToCollapsed : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture) =>
        value is null || (value is string s && s.Length == 0) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class BytesToText : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is long b ? Format(b) : "";
    public static string Format(long b) => b switch
    {
        >= 1L << 30 => $"{b / (double)(1L << 30):F2} GB",
        >= 1L << 20 => $"{b / (double)(1L << 20):F1} MB",
        >= 1L << 10 => $"{b / 1024.0:F0} KB",
        _ => $"{b} B",
    };
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class EqualsMulti : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length == 2 && Equals(values[0], values[1]);
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseBoolToVis : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
