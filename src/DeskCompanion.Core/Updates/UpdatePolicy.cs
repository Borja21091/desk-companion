namespace DeskCompanion.Core.Updates;

/// <summary>What the app is doing right now, for deciding when an automatic update may restart it.</summary>
public readonly record struct AppMoment(
    double AwaySeconds, bool SettingsOpen, bool FocusTimer, bool Laser, bool NoteWaiting, double ReadySeconds, double IdleSeconds);

public static class UpdatePolicy
{
    /// <summary>An automatic update restarts the app, so it waits for a quiet moment: every companion has been away for
    /// a while and the user is not in the middle of something. After a day it also takes a moment when the computer
    /// has not been used for five minutes, for companions that never leave.</summary>
    public static bool MayInstallNow(AppMoment m)
    {
        if (m.SettingsOpen || m.FocusTimer || m.Laser || m.NoteWaiting) return false;
        if (m.AwaySeconds >= 30) return true;
        return m.ReadySeconds >= 24 * 3600 && m.IdleSeconds >= 300;
    }
}
