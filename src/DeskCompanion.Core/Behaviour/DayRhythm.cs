using DeskCompanion.Core.Profiles;

namespace DeskCompanion.Core.Behaviour;

/// <summary>Lively in the morning and early evening, sleepy at night.</summary>
public static class DayRhythm
{
    public static double Energy(int hour) => hour switch
    {
        >= 6 and < 11 => .3, >= 13 and < 16 => -.15, >= 17 and < 20 => .15, >= 22 or < 6 => -.4, _ => 0,
    };

    public static Temperament Adjust(Temperament t, int hour) => t with { Energy = Math.Clamp(t.Energy + Energy(hour), -.2, 1.2) };
}
