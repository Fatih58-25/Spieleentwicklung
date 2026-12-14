using UnityEngine;

public class HausInnen : MonoBehaviour
{
    Renderer[] teile;
    Light[] lichter;
    Transform spieler;
    bool sichtbar = true;

    void Awake()
    {
        teile = GetComponentsInChildren<Renderer>(true);
        lichter = GetComponentsInChildren<Light>(true);
    }

    void LateUpdate()
    {
        if (spieler == null)
        {
            var s = GameObject.FindGameObjectWithTag("Player");
            if (s == null) return;
            spieler = s.transform;
        }
        bool an = spieler.position.y > 400f;
        if (an == sichtbar) return;
        sichtbar = an;
        foreach (var t in teile) t.enabled = an;
        foreach (var l in lichter) l.enabled = an;
    }
}
