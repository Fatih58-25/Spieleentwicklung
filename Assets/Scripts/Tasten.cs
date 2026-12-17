using UnityEngine;
using UnityEngine.InputSystem;

public static class Tasten
{
    public static bool Schreibt;

    public enum Aktion { Vor, Zurueck, Links, Rechts, Rennen, Springen, Schleichen, Schwert, SchwererSchlag, Tritt, Interagieren, Zielen, Deckung, Sitzen, Lampe, Gesten, Karte, Inventar, Befreien, Werte }

    public static readonly string[] Namen =
    {
        "Vorwärts", "Rückwärts", "Links", "Rechts", "Rennen", "Springen / Klettern", "Schleichen", "Schwert ziehen", "Schwerer Schlag", "Tritt",
        "Benutzen", "Gegner anvisieren", "Deckung", "Hinsetzen", "Taschenlampe", "Animationen", "Karte", "Inventar", "Befreien (festgesteckt)", "Charakterwerte"
    };

    static readonly Key[] standard =
    {
        Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.Space, Key.C, Key.Digit1, Key.R, Key.G,
        Key.E, Key.Q, Key.V, Key.X, Key.F, Key.T, Key.M, Key.I, Key.U, Key.P
    };

    static Key[] belegung;

    static Key[] Belegung
    {
        get
        {
            if (belegung != null) return belegung;
            belegung = new Key[standard.Length];
            for (int i = 0; i < standard.Length; i++) belegung[i] = (Key)PlayerPrefs.GetInt("Taste_" + (Aktion)i, (int)standard[i]);
            return belegung;
        }
    }

    public static Key Taste(Aktion a) => Belegung[(int)a];

    public static void Setze(Aktion a, Key neu)
    {
        var alt = Belegung[(int)a];
        for (int i = 0; i < Belegung.Length; i++)
        {
            if (i == (int)a || Belegung[i] != neu) continue;
            Belegung[i] = alt;
            PlayerPrefs.SetInt("Taste_" + (Aktion)i, (int)alt);
        }
        Belegung[(int)a] = neu;
        PlayerPrefs.SetInt("Taste_" + a, (int)neu);
        PlayerPrefs.Save();
    }

    public static void Zuruecksetzen()
    {
        for (int i = 0; i < standard.Length; i++) PlayerPrefs.DeleteKey("Taste_" + (Aktion)i);
        PlayerPrefs.Save();
        belegung = null;
    }

    public static bool Gedrueckt(Aktion a)
    {
        if (Schreibt) return false;
        var k = Keyboard.current;
        if (k == null) return false;
        var taste = Taste(a);
        if (taste == Key.LeftShift && k.rightShiftKey.wasPressedThisFrame) return true;
        return k[taste].wasPressedThisFrame;
    }

    public static bool Gehalten(Aktion a)
    {
        if (Schreibt) return false;
        var k = Keyboard.current;
        if (k == null) return false;
        var taste = Taste(a);
        if (taste == Key.LeftShift && k.rightShiftKey.isPressed) return true;
        return k[taste].isPressed;
    }

    public static string Anzeige(Aktion a)
    {
        var k = Keyboard.current;
        return k == null ? Taste(a).ToString() : k[Taste(a)].displayName;
    }
}
