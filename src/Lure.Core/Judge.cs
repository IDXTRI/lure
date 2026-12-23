namespace Lure;

public enum Level
{
    /// <summary>Nothing to say.</summary>
    None,
    /// <summary>Explained: noted, no alarm.</summary>
    Quiet,
    /// <summary>Cannot be explained for certain. Asks the user, never pauses.</summary>
    Ask,
    /// <summary>Went for the secrets.</summary>
    Alarm,
}

/// <param name="Secrets">Different fake secrets this program opened.</param>
/// <param name="Ordinary">Different files it opened in the folders that hold nothing of value.</param>
/// <param name="FileTool">A plain copy, zip or search tool, with no other program behind it.</param>
/// <param name="Trusted">Runs from a place only an administrator can change, or carries a valid signature. Asked only when needed.</param>
public sealed record Facts(Kind Kind, bool AdminOnly, bool ScriptEngine, int Secrets, int Ordinary, Func<bool> Trusted, bool FileTool = false);

public sealed record Verdict(Level Level, bool MayPause, string Why);

/// <summary>Turns evidence into a verdict. No program is known by its name here.</summary>
public static class Judge
{
    /// <summary>This many ordinary files first, and the program is going through everything rather than picking.</summary>
    public const int GoingThroughEverything = 2;

    public static Verdict Decide(Facts f)
    {
        if (f.Secrets == 0) return new(Level.None, false, "");
        switch (f.Kind)
        {
            case Kind.Security: return new(Level.Quiet, false, "It is your antivirus. Windows runs it in a protected mode that other programs cannot get.");
            case Kind.Service: return new(Level.Quiet, false, "It is Windows itself or a background service, such as search or backup.");
            case Kind.Explorer: return new(Level.Quiet, false, "It is the Windows desktop: somebody was looking through folders.");
            case Kind.Unknown: return new(Level.Ask, false, "It ended before LURE could look at it.");
        }
        if (f.Ordinary >= GoingThroughEverything)
            return !f.ScriptEngine && f.Trusted()
                ? new(Level.Quiet, false, "It went through everything, ordinary files too, like a backup, a search or a zip does.")
                : new(Level.Ask, false, "It went through everything, ordinary files too. A backup does that, but LURE does not know this program.");
        if (f.Kind == Kind.WindowsPart) return new(Level.Ask, false, "It is part of Windows, so LURE leaves it alone. If you opened this file yourself, all is well.");
        if (f.FileTool) return new(Level.Ask, false, "A copy or search tool opened your fake secrets, and LURE cannot see who told it to.");
        // An installed program can only be put there by an administrator. A browser that imports passwords from another one is such a case.
        if (f.Kind == Kind.Program && f.AdminOnly) return new(Level.Alarm, false, "It went straight for the secrets. It is an installed program, so LURE does not pause it.");
        return new(Level.Alarm, true, "It went straight for the secrets and left the ordinary files alone.");
    }
}
