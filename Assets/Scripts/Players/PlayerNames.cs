using System.Text;

// Custom player names typed in the main menu. An empty name means "use the default"
// ("Player 1" / "Player 2"). Stored via SaveSystem.Current, so names survive restarts.
public static class PlayerNames
{
    public const int MaxLength = 12;

    static string Key(int id) => $"player{id}_name";

    public static string Default(int id) => $"Player {id}";

    // The typed name, or "" when the player kept the default. id is 1 or 2.
    public static string GetCustom(int id) => Sanitize(SaveSystem.Current.LoadString(Key(id), ""));

    // The name to show in the game.
    public static string Get(int id)
    {
        string custom = GetCustom(id);
        return custom.Length > 0 ? custom : Default(id);
    }

    public static void Set(int id, string name)
    {
        SaveSystem.Current.SaveString(Key(id), Sanitize(name));
        SaveSystem.Current.Flush();
    }

    // Drops what the UI font can't draw or TextMeshPro would treat as markup: control
    // characters, emoji (surrogate pairs) and angle brackets.
    static string Sanitize(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";

        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            if (!char.IsControl(c) && !char.IsSurrogate(c) && c != '<' && c != '>') sb.Append(c);

        string clean = sb.ToString().Trim();
        return clean.Length <= MaxLength ? clean : clean.Substring(0, MaxLength).TrimEnd();
    }
}
