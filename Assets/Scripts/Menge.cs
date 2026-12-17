using UnityEngine;

public static class Menge
{
    const string Schluessel = "Menge";
    static readonly float[] anteile = { 1f, 0.6f, 0.3f };

    public static int Stufe
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Schluessel, 0), 0, anteile.Length - 1);
        set
        {
            PlayerPrefs.SetInt(Schluessel, value);
            PlayerPrefs.Save();
        }
    }

    public static float Anteil => anteile[Stufe];

    public static int Von(int viele) => Mathf.RoundToInt(viele * Anteil);

    public static bool Behalten(int i) => Mathf.FloorToInt((i + 1) * Anteil + 0.001f) > Mathf.FloorToInt(i * Anteil + 0.001f);
}
