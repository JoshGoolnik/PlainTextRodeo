using System.Windows.Input;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// A command that runs an action. Menu items and key bindings in WPF bind to ICommand properties, and this is the smallest useful ICommand.
/// (ICommand lives in System.Windows.Input, but in plain .NET rather than WPF, so the view model project can still use it.)
/// </summary>
public sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    // For the commands that don't need the parameter, which is most of them
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    // WPF listens to this, and asks CanExecute again when it's raised. A menu item greys itself out when the answer is false
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute is null || canExecute(parameter);

    public void Execute(object? parameter) => execute(parameter);

    // Call this when something that canExecute depends on has changed
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
