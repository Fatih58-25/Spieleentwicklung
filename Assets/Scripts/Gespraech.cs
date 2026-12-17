using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class Gespraech : MonoBehaviour
{
    string sprecher = "";
    string satz = "";
    string[] wahl;
    int gewaehlt = -1;
    bool sichtbar;
    float seit;
    string zurufSprecher = "";
    string zuruf = "";
    float zurufBis;
    CursorLockMode vorherigeSperre;
    bool vorherigSichtbar;
    GUIStyle nameStil, textStil, knopf, hinweis;

    public int Wahl => gewaehlt;
    public bool Sichtbar => sichtbar;

    public IEnumerator Sage(string wer, string text)
    {
        sprecher = wer;
        satz = SpielerWahl.Einsetzen(text);
        wahl = null;
        sichtbar = true;
        zurufBis = 0f;
        seit = Time.unscaledTime;
        yield return null;
        while (sichtbar && !Weiter()) yield return null;
        sichtbar = false;
    }

    public IEnumerator Waehle(string wer, string text, params string[] moeglich)
    {
        sprecher = wer;
        satz = SpielerWahl.Einsetzen(text);
        wahl = moeglich;
        gewaehlt = -1;
        sichtbar = true;
        zurufBis = 0f;
        seit = Time.unscaledTime;
        vorherigeSperre = Cursor.lockState;
        vorherigSichtbar = Cursor.visible;
        yield return null;
        while (sichtbar && gewaehlt < 0)
        {
            var k = Keyboard.current;
            if (Time.timeScale > 0f)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (k != null && Time.unscaledTime - seit > 0.3f)
                {
                    if (k.digit1Key.wasPressedThisFrame) gewaehlt = 0;
                    else if (moeglich.Length > 1 && k.digit2Key.wasPressedThisFrame) gewaehlt = 1;
                }
            }
            yield return null;
        }
        sichtbar = false;
        wahl = null;
        Cursor.lockState = vorherigeSperre;
        Cursor.visible = vorherigSichtbar;
    }

    public void Zuruf(string wer, string text, float sekunden)
    {
        zurufSprecher = wer;
        zuruf = SpielerWahl.Einsetzen(text);
        zurufBis = Time.time + sekunden;
    }

    public void Abbrechen()
    {
        if (wahl != null)
        {
            Cursor.lockState = vorherigeSperre;
            Cursor.visible = vorherigSichtbar;
        }
        sichtbar = false;
        wahl = null;
        zurufBis = 0f;
    }

    bool Weiter()
    {
        if (Time.timeScale <= 0f || Time.unscaledTime - seit < 0.3f) return false;
        var k = Keyboard.current;
        var m = Mouse.current;
        if (k != null && (Tasten.Gedrueckt(Tasten.Aktion.Interagieren) || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) return true;
        return m != null && m.leftButton.wasPressedThisFrame;
    }

    void Stile(float s)
    {
        if (nameStil == null)
        {
            nameStil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
            textStil = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            knopf = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            hinweis = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight };
        }
        nameStil.fontSize = Mathf.RoundToInt(26f * s);
        textStil.fontSize = Mathf.RoundToInt(28f * s);
        knopf.fontSize = Mathf.RoundToInt(26f * s);
        hinweis.fontSize = Mathf.RoundToInt(17f * s);
        textStil.normal.textColor = Color.white;
        hinweis.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
    }

    static void Flaeche(Rect r, Color farbe)
    {
        var alt = GUI.color;
        GUI.color = farbe;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = alt;
    }

    void OnGUI()
    {
        if (Time.timeScale <= 0f) return;
        GUI.depth = -60;
        float s = Screen.height / 1080f;
        Stile(s);
        float b = Mathf.Min(1200f * s, Screen.width - 40f);
        var r = new Rect((Screen.width - b) / 2f, Screen.height - 280f * s, b, 190f * s);
        if (sichtbar)
        {
            Flaeche(r, new Color(0.05f, 0.05f, 0.07f, 0.85f));
            nameStil.normal.textColor = sprecher == "Du" ? new Color(0.55f, 0.85f, 1f) : new Color(0.95f, 0.82f, 0.45f);
            GUI.Label(new Rect(r.x + 28f * s, r.y + 14f * s, b - 56f * s, 34f * s), sprecher == "Du" ? SpielerWahl.Name : sprecher, nameStil);
            GUI.Label(new Rect(r.x + 28f * s, r.y + 56f * s, b - 56f * s, 120f * s), satz, textStil);
            if (wahl == null) GUI.Label(new Rect(r.x, r.y, b - 16f * s, r.height - 10f * s), "[" + Tasten.Anzeige(Tasten.Aktion.Interagieren) + "] / Klick: weiter", hinweis);
            else
            {
                float breit = 320f * s;
                float x = r.x + b - wahl.Length * (breit + 16f * s);
                for (int i = 0; i < wahl.Length; i++)
                    if (GUI.Button(new Rect(x + i * (breit + 16f * s), r.yMax - 76f * s, breit, 60f * s), wahl[i], knopf)) gewaehlt = i;
            }
        }
        else if (Time.time < zurufBis)
        {
            var z = new Rect(r.x, Screen.height - 230f * s, b, 100f * s);
            var text = string.IsNullOrEmpty(zurufSprecher) ? zuruf : (zurufSprecher == "Du" ? SpielerWahl.Name : zurufSprecher) + ": " + zuruf;
            textStil.alignment = TextAnchor.MiddleCenter;
            textStil.normal.textColor = Color.black;
            GUI.Label(new Rect(z.x + 2f, z.y + 2f, z.width, z.height), text, textStil);
            textStil.normal.textColor = Color.white;
            GUI.Label(z, text, textStil);
            textStil.alignment = TextAnchor.UpperLeft;
        }
    }
}
