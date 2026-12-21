using System;

/// <summary>
/// Localized text with the English text written at the call site:
/// <code>title.text = Loc.T("Shop_Title", "SHOP");
/// label.text = Loc.F("Event_Day", "DAY {0} OF {1}", day, total);</code>
/// The English text is shown while the table has no row for the ID (new key not in the sheet yet,
/// test scene without a LocalizationManager), so a missing key never reaches the player as "[id]".
/// The editor key scan reads these calls to list the rows the sheet is missing: keep both the ID
/// and the English text as plain string literals.
/// </summary>
public static class Loc
{
    /// <summary>Text for <paramref name="id"/> in the current language, or <paramref name="english"/> when the table has no such row.</summary>
    public static string T(string id, string english)
    {
        return LocalizationManager.TryGet(id, out string text) ? text : english;
    }

    /// <summary>Like <see cref="T"/>, then fills {0}, {1}... with <paramref name="args"/>.</summary>
    public static string F(string id, string englishFormat, params object[] args)
    {
        string template = T(id, englishFormat);
        if (args == null || args.Length == 0) return template;
        try
        {
            return string.Format(template, args);
        }
        catch (FormatException)
        {
            // The table row does not match the arguments this call passes (stale row): use the code's text.
            try { return string.Format(englishFormat, args); }
            catch (FormatException) { return englishFormat; }
        }
    }

    /// <summary>
    /// A text that is chosen now and shown later, such as a status kept by a service. Store the
    /// result and read <see cref="LocalizedMessage.Text"/> when displaying it: the player then sees
    /// it in the language active at that moment, not the one active when it was chosen.
    /// </summary>
    public static LocalizedMessage Key(string id, string english)
    {
        return new LocalizedMessage(id, english);
    }

    /// <summary>
    /// Breaks a short label into two lines at the space closest to its middle. Use it for labels that
    /// are laid out in two lines, instead of putting a line break inside the translatable text.
    /// </summary>
    public static string TwoLines(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('\n') >= 0) return text;
        int best = -1;
        float middle = (text.Length - 1) * 0.5f;
        for (int i = 1; i < text.Length - 1; i++)
        {
            if (text[i] != ' ') continue;
            if (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle)) best = i;
        }
        return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
    }
}

/// <summary>An ID with its English text, resolved to the player's language when read. See <see cref="Loc.Key"/>.</summary>
public readonly struct LocalizedMessage : IEquatable<LocalizedMessage>
{
    public readonly string Id;
    public readonly string English;

    /// <param name="id">Sheet ID. Null or empty: the message is not translated and always reads as <paramref name="english"/>.</param>
    public LocalizedMessage(string id, string english)
    {
        Id = id;
        English = english;
    }

    /// <summary>The message in the current language; the English text while the table has no row for the ID.</summary>
    public string Text => string.IsNullOrEmpty(Id) ? English ?? "" : Loc.T(Id, English ?? "");

    public bool IsEmpty => string.IsNullOrEmpty(Id) && string.IsNullOrEmpty(English);

    public override string ToString() => Text;
    public bool Equals(LocalizedMessage other) => Id == other.Id && English == other.English;
    public override bool Equals(object other) => other is LocalizedMessage message && Equals(message);
    public override int GetHashCode() => (Id ?? "").GetHashCode() ^ (English ?? "").GetHashCode();
    public static bool operator ==(LocalizedMessage a, LocalizedMessage b) => a.Equals(b);
    public static bool operator !=(LocalizedMessage a, LocalizedMessage b) => !a.Equals(b);
}
