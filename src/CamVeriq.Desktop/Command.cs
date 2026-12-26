using System.Windows.Input;

namespace CamVeriq.Desktop;

public sealed class Command(Action action, Func<bool>? allowed = null) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => allowed?.Invoke() ?? true;
    public void Execute(object? parameter) => action();
}

public sealed class AsyncCommand(Func<Task> action, Func<bool> allowed) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => allowed();

    public async void Execute(object? parameter)
    {
        if (CanExecute(parameter))
            await action();
    }
}
