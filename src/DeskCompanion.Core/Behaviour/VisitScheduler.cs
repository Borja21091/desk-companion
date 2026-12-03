using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Behaviour;

/// <summary>Decides when the companion comes on its own and when a visit is over.</summary>
public sealed class VisitScheduler
{
    private readonly Random _random;
    private double _untilNext;
    private double _left;
    private VisitFrequency _frequency;

    public VisitScheduler(Random random, Settings s, bool soon = true)
    {
        _random = random;
        _frequency = s.Frequency;
        _untilNext = soon ? 4 + random.NextDouble() * 10 : Interval(s.Frequency);
    }

    /// <summary>True when a visit should start now.</summary>
    public bool TickAway(double dt, Settings s, bool quiet)
    {
        if (s.Frequency != _frequency)
        {
            _frequency = s.Frequency;
            _untilNext = Math.Min(_untilNext, Interval(_frequency));
        }
        _untilNext -= dt;
        if (_untilNext > 0 || !s.OwnVisits) return false;
        if (quiet)
        {
            _untilNext = 30 + _random.NextDouble() * 60;
            return false;
        }
        return true;
    }

    public void Begin(Settings s, bool asked)
    {
        double max = s.MaxVisitMinutes == 0 ? double.PositiveInfinity : s.MaxVisitMinutes * 60;
        _left = asked ? max : Math.Min(max, 90 + _random.NextDouble() * 8 * 60);
        if (s.MaxVisitMinutes == 0 && !asked) _left = max;
    }

    /// <summary>The visit lasts at least this much longer.</summary>
    public void Extend(double seconds) => _left = Math.Max(_left, seconds);

    /// <summary>True when the visit is over.</summary>
    public bool TickPresent(double dt) => (_left -= dt) <= 0;

    public void End(Settings s) => _untilNext = Interval(s.Frequency);

    private double Interval(VisitFrequency f)
    {
        var (lo, hi) = f switch { VisitFrequency.Rare => (20, 45), VisitFrequency.Often => (1.5, 4), _ => (6.0, 15.0) };
        return 60 * (lo + (hi - lo) * _random.NextDouble());
    }
}
