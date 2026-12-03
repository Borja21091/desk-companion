using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Behaviour;

/// <summary>0 = satisfied, 1 = strong. Needs only bias choices; nothing bad ever happens.</summary>
public sealed class Needs
{
    public double Rest { get; set; } = .3;
    public double Hunger { get; set; } = .3;
    public double Boredom { get; set; } = .4;
    public double Affection { get; set; } = .4;

    public void Tick(double dt, Temperament t)
    {
        double h = dt / 3600;
        Rest = Up(Rest, h * (1.6 - t.Energy));
        Hunger = Up(Hunger, h * .5);
        Boredom = Up(Boredom, h * (2 + 2 * t.Curiosity));
        Affection = Up(Affection, h * (.5 + 1.5 * t.Affection));
    }

    /// <summary>Time while the app was not running. Needs grow only to a moderate level: a holiday has no bad effect.</summary>
    public void CatchUp(double seconds, Temperament t)
    {
        var (r, h, b, a) = (Rest, Hunger, Boredom, Affection);
        Tick(Math.Clamp(seconds, 0, 30 * 86400), t);
        Rest = Math.Max(0, r - seconds / 3600 * .25); // it slept meanwhile
        Hunger = Math.Max(h, Math.Min(Hunger, .7));
        Boredom = Math.Max(b, Math.Min(Boredom, .7));
        Affection = Math.Max(a, Math.Min(Affection, .7));
    }

    public Needs Clamped()
    {
        static double C(double v) => double.IsFinite(v) ? Math.Clamp(v, 0, 1) : .4;
        (Rest, Hunger, Boredom, Affection) = (C(Rest), C(Hunger), C(Boredom), C(Affection));
        return this;
    }

    private static double Up(double v, double d) => Math.Min(1, v + d);
}
