using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Behaviour;

/// <summary>One thing the companion may decide to do. Trait values are exponents: +2 strongly prefers high, -2 strongly prefers low.</summary>
public sealed record ActionDef(string Name, double Weight)
{
    public double Energy { get; init; }
    public double Affection { get; init; }
    public double Curiosity { get; init; }
    public double Mischief { get; init; }
    public double Boldness { get; init; }
    public Func<Needs, double>? Need { get; init; }
    public double Cooldown { get; init; } = 10;
}

public sealed class Brain(Random random)
{
    private readonly Dictionary<string, double> _lastUse = [];
    private string _previous = "";

    public static double Score(ActionDef a, Temperament t, Needs n)
    {
        double e = a.Energy * (t.Energy - .5) + a.Affection * (t.Affection - .5) + a.Curiosity * (t.Curiosity - .5) +
                   a.Mischief * (t.Mischief - .5) + a.Boldness * (t.Boldness - .5);
        return a.Weight * Math.Exp(e * 2) * (a.Need is null ? 1 : .25 + 1.5 * a.Need(n));
    }

    /// <summary>Picks one of the possible actions, or null when all are cooling down.</summary>
    public ActionDef? Choose(IReadOnlyList<ActionDef> possible, Temperament t, Needs n, double now)
    {
        Span<double> scores = new double[possible.Count];
        double total = 0;
        for (int i = 0; i < possible.Count; i++)
        {
            var a = possible[i];
            bool cooling = _lastUse.TryGetValue(a.Name, out double last) && now - last < a.Cooldown;
            scores[i] = cooling || a.Name == _previous && possible.Count > 3 ? 0 : Score(a, t, n);
            total += scores[i];
        }
        if (total <= 0) return null;
        double pick = random.NextDouble() * total;
        for (int i = 0; i < possible.Count; i++)
        {
            pick -= scores[i];
            if (pick < 0 && scores[i] > 0)
            {
                _previous = possible[i].Name;
                _lastUse[_previous] = now;
                return possible[i];
            }
        }
        return null;
    }
}
