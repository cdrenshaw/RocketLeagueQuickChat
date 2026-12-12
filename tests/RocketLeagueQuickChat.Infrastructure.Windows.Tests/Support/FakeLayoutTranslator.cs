using RocketLeagueQuickChat.Infrastructure.Windows.Typing;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// A layout made of rows: what one key types plain, with Shift, with Caps Lock, and with both. Null is nothing or a dead
/// key. Each character's virtual key and scan code are whatever the test says.
/// </summary>
internal sealed class FakeLayoutTranslator : ILayoutTranslator
{
    private readonly Dictionary<ushort, (uint ScanCode, char?[] Types)> keys = [];

    /// <param name="virtualKey">The key.</param>
    /// <param name="scanCode">Its scan code, 0 for none.</param>
    /// <param name="types">Plain, Shift, Caps Lock, Shift with Caps Lock.</param>
    public FakeLayoutTranslator Key(ushort virtualKey, uint scanCode, params char?[] types)
    {
        Assert.Equal(4, types.Length);
        keys.Add(virtualKey, (scanCode, types));
        return this;
    }

    /// <summary>The first key added with the scan code.</summary>
    public ushort KeyAt(ushort scanCode) => keys.FirstOrDefault(key => key.Value.ScanCode == scanCode).Key;

    public uint ScanCodeFor(ushort virtualKey) => keys.TryGetValue(virtualKey, out var key) ? key.ScanCode : 0;

    public char? CharacterOf(ushort virtualKey, uint scanCode, bool shift, bool capsLock)
    {
        Assert.Equal(keys[virtualKey].ScanCode, scanCode);
        return keys[virtualKey].Types[(shift ? 1 : 0) + (capsLock ? 2 : 0)];
    }
}
