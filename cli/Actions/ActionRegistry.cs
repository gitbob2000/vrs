using System.Collections;

namespace cli.Actions;

/// <summary>
/// Holds every registered action and finds them by command name or shortcut.
/// </summary>
public sealed class ActionRegistry : IEnumerable<ICliAction>
{
    private readonly List<ICliAction> _actions = new();
    private readonly Dictionary<string, ICliAction> _command = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<KeyGesture, ICliAction> _shortcut = new();

    /// <summary>
    /// Adds an action. Throws if a command name or shortcut is already taken.
    /// </summary>
    public ActionRegistry Register(ICliAction action)
    {
        foreach (string command in action.Commands)
            if (_command.TryGetValue(command, out ICliAction? existing))
                throw new InvalidOperationException($"Command '{command}' is used by both {existing.Name} and {action.Name}.");

        foreach (KeyGesture shortcut in action.Shortcuts)
            if (_shortcut.TryGetValue(shortcut, out ICliAction? existing))
                throw new InvalidOperationException($"Shortcut {shortcut} is used by both {existing.Name} and {action.Name}.");

        foreach (string command in action.Commands) _command[command] = action;
        foreach (KeyGesture shortcut in action.Shortcuts) _shortcut[shortcut] = action;
        _actions.Add(action);
        return this;
    }

    public ICliAction? Find(string command) => _command.GetValueOrDefault(command);

    public ICliAction? Find(KeyGesture shortcut) => _shortcut.GetValueOrDefault(shortcut);

    public IEnumerable<string> AllCommands => _command.Keys;

    public IEnumerator<ICliAction> GetEnumerator() => _actions.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}