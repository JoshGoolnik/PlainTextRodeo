using System.Windows.Input;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// A command that runs an action. Menu items and key bindings in WPF bind to ICommand properties, and this is the smallest useful ICommand.
/// (ICommand lives in System.Windows.Input, but in plain .NET rather than WPF, so the view model project can still use it.)
/// </summary>
public sealed class RelayCommand(Action execute) : ICommand
{
    // These commands can always run, so CanExecute never changes and nothing ever needs to subscribe.
    // The empty add/remove stops the compiler warning that the event is never used
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
