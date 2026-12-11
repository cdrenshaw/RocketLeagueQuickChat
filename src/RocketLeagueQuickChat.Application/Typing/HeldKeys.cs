namespace RocketLeagueQuickChat.Application.Typing;

/// <summary>
/// The keys a batch holds down, by virtual-key code, ordered by when each last went from up to down. Each keeps the
/// press that put it down, so its release goes the same way.
/// </summary>
internal sealed class HeldKeys
{
    private readonly List<KeyEvent> presses = [];

    public int Count => presses.Count;

    public bool Contains(ushort virtualKey) => IndexOf(virtualKey) >= 0;

    /// <summary>A key-down adds its key if it isn't held; a key-up removes its key if it is.</summary>
    public void Apply(KeyEvent keyEvent)
    {
        var index = IndexOf(keyEvent.Key.VirtualKey);
        if (keyEvent.IsKeyUp)
        {
            if (index >= 0)
            {
                presses.RemoveAt(index);
            }
        }
        else if (index < 0)
        {
            presses.Add(keyEvent);
        }
    }

    public void Apply(ReadOnlySpan<KeyEvent> events)
    {
        foreach (var keyEvent in events)
        {
            Apply(keyEvent);
        }
    }

    /// <summary>How many keys would be held after <paramref name="events"/>, without changing anything.</summary>
    public int CountAfter(ReadOnlySpan<KeyEvent> events)
    {
        var count = presses.Count;
        for (var i = 0; i < events.Length; i++)
        {
            var virtualKey = events[i].Key.VirtualKey;
            if (IsDecidedLater(events, i, virtualKey))
            {
                continue;
            }

            var wasHeld = Contains(virtualKey);
            var isHeld = !events[i].IsKeyUp;
            if (isHeld != wasHeld)
            {
                count += isHeld ? 1 : -1;
            }
        }

        return count;
    }

    /// <summary>
    /// Adds every key-down's key as if no key-up went in. After an injector exception, any prefix of the batch may have
    /// gone in, so every key it pressed may be down.
    /// </summary>
    public void AddPressed(ReadOnlySpan<KeyEvent> events)
    {
        foreach (var keyEvent in events)
        {
            if (!keyEvent.IsKeyUp)
            {
                Apply(keyEvent);
            }
        }
    }

    /// <summary>A key-up for each held key, latest press first, each in its press's mode; then nothing is held.</summary>
    public KeyEvent[] ReleaseAll()
    {
        var releases = new KeyEvent[presses.Count];
        for (var i = 0; i < releases.Length; i++)
        {
            var press = presses[presses.Count - 1 - i];
            releases[i] = KeyEvent.Up(press.Key, press.Mode);
        }

        presses.Clear();
        return releases;
    }

    private static bool IsDecidedLater(ReadOnlySpan<KeyEvent> events, int index, ushort virtualKey)
    {
        for (var i = index + 1; i < events.Length; i++)
        {
            if (events[i].Key.VirtualKey == virtualKey)
            {
                return true;
            }
        }

        return false;
    }

    private int IndexOf(ushort virtualKey)
    {
        for (var i = 0; i < presses.Count; i++)
        {
            if (presses[i].Key.VirtualKey == virtualKey)
            {
                return i;
            }
        }

        return -1;
    }
}
