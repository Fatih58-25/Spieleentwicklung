using UnityEngine;

public class FabrikGrenze : MonoBehaviour
{
    const float MitteX = -165f;
    const float MitteZ = -1261f;
    const float ZaunRadius = 1262f;
    const float Aussen = 1815f;
    const float VonGrad = 108f;
    const float BisGrad = 162f;
    const float Vorfeld = 90f;

    Transform spieler;
    float naechste;

    public static bool Jenseits(Vector3 ort, float rand)
    {
        float x = ort.x - MitteX, z = ort.z - MitteZ;
        float r = Mathf.Sqrt(x * x + z * z);
        if (r < ZaunRadius + rand || r > Aussen) return false;
        float grad = Mathf.Repeat(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 360f);
        return grad > VonGrad && grad < BisGrad;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Starten()
    {
        if (FindFirstObjectByType<FabrikGrenze>() != null) return;
        var go = new GameObject("FabrikGrenze");
        DontDestroyOnLoad(go);
        go.AddComponent<FabrikGrenze>();
    }

    void Update()
    {
        if (Time.time < naechste) return;
        naechste = Time.time + 0.5f;
        if (spieler == null)
        {
            var s = GameObject.FindGameObjectWithTag("Player");
            if (s == null) return;
            spieler = s.transform;
        }
        if (!Jenseits(spieler.position, 2f)) return;
        foreach (var w in FindObjectsByType<Waechter>(FindObjectsSortMode.None))
            if (!w.Tot && Jenseits(w.transform.position, -Vorfeld)) w.Reizen(10f);
        foreach (var r in FindObjectsByType<RobotAI>(FindObjectsSortMode.None))
            if (Jenseits(r.transform.position, -Vorfeld)) r.Reizen(10f);
        foreach (var r in FindObjectsByType<RoboterWaffe>(FindObjectsSortMode.None))
            if (Jenseits(r.transform.position, -Vorfeld)) r.Reizen(10f);
    }
}
