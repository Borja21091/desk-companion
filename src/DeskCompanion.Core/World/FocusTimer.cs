namespace DeskCompanion.Core.World;

public enum FocusPhase { Off, Work, Break }

/// <summary>Work and break periods, one after the other, until stopped.</summary>
public sealed class FocusTimer
{
    public FocusPhase Phase { get; private set; }
    /// <summary>Seconds left in this period.</summary>
    public double Left { get; private set; }
    public int Rounds { get; private set; }

    public void Start(int workMinutes)
    {
        Phase = FocusPhase.Work;
        Left = workMinutes * 60;
        Rounds = 0;
    }

    public void Stop() => (Phase, Left) = (FocusPhase.Off, 0);

    /// <summary>True when the phase changed.</summary>
    public bool Tick(double dt, int workMinutes, int breakMinutes)
    {
        if (Phase == FocusPhase.Off || (Left -= dt) > 0) return false;
        if (Phase == FocusPhase.Work) Rounds++;
        Phase = Phase == FocusPhase.Work ? FocusPhase.Break : FocusPhase.Work;
        Left = (Phase == FocusPhase.Work ? workMinutes : breakMinutes) * 60;
        return true;
    }
}
