using Microsoft.Extensions.Logging;

namespace Store.Messaging;

// Work a message handler wants done once its changes are really saved, such as telling the browser.
// It is best effort: nothing is repeated if it fails. Use the outbox for anything that must arrive.
public class AfterCommit(ILogger<AfterCommit> logger)
{
    private readonly List<Func<Task>> _actions = [];

    public void Run(Func<Task> action) => _actions.Add(action);

    internal void Clear() => _actions.Clear();

    internal async Task RunAllAsync()
    {
        foreach (var action in _actions)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Work after saving a message failed");
            }
        }

        _actions.Clear();
    }
}
