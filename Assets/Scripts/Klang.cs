using UnityEngine;

public class Klang : ScriptableObject
{
    public AudioClip klopfen;
    public AudioClip tuer;
    public AudioClip schritt;
    public AudioClip schwertSummen;
    public AudioClip schwertKampf;
    public AudioClip motorradStart;
    public AudioClip motorradLeerlauf;
    public AudioClip motorradSchnell;

    static Klang alle;

    public static Klang Alle
    {
        get
        {
            if (alle == null) alle = Resources.Load<Klang>("Klaenge");
            return alle;
        }
    }

    public static AudioSource Quelle(GameObject traeger, float lautstaerke, float raum, float weite)
    {
        var q = traeger.AddComponent<AudioSource>();
        q.playOnAwake = false;
        q.spatialBlend = raum;
        q.rolloffMode = AudioRolloffMode.Linear;
        q.minDistance = 2f;
        q.maxDistance = weite;
        q.dopplerLevel = 0f;
        q.volume = lautstaerke;
        return q;
    }

    public static void Spiele(AudioClip clip, float lautstaerke = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("Ton");
        var q = Quelle(go, lautstaerke, 0f, 20f);
        q.clip = clip;
        q.Play();
        Destroy(go, clip.length + 0.2f);
    }

    public static void Tuer()
    {
        if (Alle != null) Spiele(Alle.tuer, 0.8f);
    }
}
