using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Base class for view models. WPF bindings listen for PropertyChanged, and redraw whatever is bound to the property that changed.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    // [CallerMemberName] fills in the name of the calling property automatically, so a setter can just call OnPropertyChanged()
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    // Sets the field and raises PropertyChanged, but only when the value actually changed.
    // Returns true if it changed, so a setter can do extra work (like re-parsing) only when it needs to
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
