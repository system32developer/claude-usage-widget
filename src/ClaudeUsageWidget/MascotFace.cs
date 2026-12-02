namespace ClaudeUsageWidget;

public static class MascotFace
{
    // Weekly limit overrides session; percentages are compared as displayed (rounded).
    public static string For(double? session, double? weekly)
    {
        if (weekly is { } w && Math.Round(w) >= 100) return "dead";
        if (session is not { } s) return "normal";
        s = Math.Round(s);
        if (s >= 100) return "sleep";
        if (s >= 80) return "scared";
        if (s >= 50) return "sweat";
        if (s >= 20) return "normal";
        return "happy";
    }
}
