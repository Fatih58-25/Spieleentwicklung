using UnityEngine;

public static class SpielerWahl
{
    const string Schluessel = "SpielerName";
    public const int Laenge = 16;

    public static bool Weiblich;
    static string name = "";

    public static string Name
    {
        get
        {
            if (!string.IsNullOrEmpty(name)) return name;
            return Weiblich ? "Lina" : "Alex";
        }
    }

    public static string Gespeichert => PlayerPrefs.GetString(Schluessel, "");

    public static void Benennen(string eingabe)
    {
        name = (eingabe ?? "").Trim();
        if (name.Length > Laenge) name = name.Substring(0, Laenge);
        if (name.Length == 0) return;
        PlayerPrefs.SetString(Schluessel, name);
        PlayerPrefs.Save();
    }

    public static string Einsetzen(string text)
    {
        return string.IsNullOrEmpty(text) ? text : text.Replace("{name}", Name);
    }

    public static string Je(string mann, string frau)
    {
        return Weiblich ? frau : mann;
    }
}
