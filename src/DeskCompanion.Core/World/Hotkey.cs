namespace DeskCompanion.Core.World;

/// <summary>A key combination such as "Ctrl+Alt+Shift+C". Meta is the Windows key or Command.</summary>
public sealed record Hotkey(bool Ctrl, bool Alt, bool Shift, bool Meta, string Key)
{
    /// <summary>Returns null for an empty or unusable text. At least one modifier besides Shift is needed.</summary>
    public static Hotkey? Parse(string? text)
    {
        bool c = false, a = false, s = false, m = false;
        string? key = null;
        foreach (var part in (text ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": c = true; break;
                case "alt" or "option": a = true; break;
                case "shift": s = true; break;
                case "win" or "cmd" or "meta" or "command": m = true; break;
                default:
                    if (key is not null) return null;
                    key = part.ToUpperInvariant();
                    break;
            }
        bool letter = key is { Length: 1 } && (char.IsAsciiLetterUpper(key[0]) || char.IsAsciiDigit(key[0]));
        bool function = key is not null && key.StartsWith('F') && int.TryParse(key.AsSpan(1), out int n) && n is >= 1 and <= 12;
        return (letter || function) && (c || a || m) ? new Hotkey(c, a, s, m, key!) : null;
    }

    public override string ToString() => string.Join("+", new[] { Ctrl ? "Ctrl" : "", Alt ? "Alt" : "", Shift ? "Shift" : "", Meta ? "Meta" : "", Key }.Where(p => p != ""));
}
