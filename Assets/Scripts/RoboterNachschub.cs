using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class RoboterNachschub : MonoBehaviour
{
    class Eintrag
    {
        public EnemyHitReceiver leben;
        public GameObject vorlage;
        public GameObject wurzel;
        public Transform eltern;
        public Vector3 ort;
        public Quaternion drehung;
        public float rueck = -1f;
    }

    public Vector2 wartezeit = new Vector2(25f, 45f);
    public float mindestAbstand = 60f;

    readonly List<Eintrag> eintraege = new List<Eintrag>();
    readonly HashSet<int> bekannt = new HashSet<int>();
    GameObject lager;
    float suche;
    int zaehler;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Starten()
    {
        var go = new GameObject("RoboterNachschub");
        DontDestroyOnLoad(go);
        go.AddComponent<RoboterNachschub>();
    }

    void Awake()
    {
        lager = new GameObject("Roboter_Vorlagen");
        lager.SetActive(false);
        lager.transform.SetParent(transform, false);
    }

    void Anmelden()
    {
        foreach (var r in FindObjectsByType<EnemyHitReceiver>(FindObjectsSortMode.None))
        {
            if (!r.nurKlinge || r.IsDead || r.GetComponentInParent<Waechter>() != null) continue;
            var m = r.GetComponentInParent<MaschinenPatrouille>();
            var wurzel = m != null ? m.gameObject : r.gameObject;
            if (!bekannt.Add(wurzel.GetInstanceID())) continue;
            var vorlage = Instantiate(wurzel, lager.transform);
            vorlage.name = wurzel.name;
            eintraege.Add(new Eintrag
            {
                leben = r,
                vorlage = vorlage,
                wurzel = wurzel,
                eltern = wurzel.transform.parent,
                ort = wurzel.transform.position,
                drehung = wurzel.transform.rotation
            });
        }
    }

    void Update()
    {
        if (Time.timeScale <= 0f || Anlage.Stillgelegt) return;
        if (Time.time >= suche)
        {
            suche = Time.time + 8f;
            Anmelden();
        }
        var kamera = Camera.main;
        if (kamera == null) return;
        var auge = kamera.transform.position;
        foreach (var e in eintraege)
        {
            if (e.leben != null && !e.leben.IsDead)
            {
                e.rueck = -1f;
                continue;
            }
            if (e.rueck < 0f)
            {
                e.rueck = Time.time + Random.Range(wartezeit.x, wartezeit.y);
                continue;
            }
            if (Time.time < e.rueck) continue;
            e.rueck = Neu(e, auge) ? -1f : Time.time + 4f;
        }
    }

    bool Neu(Eintrag e, Vector3 auge)
    {
        if (e.vorlage == null) return false;
        var d = e.ort - auge;
        d.y = 0f;
        if (d.magnitude < mindestAbstand) return false;
        if (e.wurzel != null) Destroy(e.wurzel);
        var go = Instantiate(e.vorlage, e.eltern, false);
        go.name = e.vorlage.name + "_" + (++zaehler);
        go.transform.SetPositionAndRotation(e.ort, e.drehung);
        go.SetActive(true);
        var leben = go.GetComponentsInChildren<EnemyHitReceiver>().FirstOrDefault(x => x.nurKlinge);
        if (leben == null)
        {
            Destroy(go);
            return false;
        }
        e.wurzel = go;
        e.leben = leben;
        return true;
    }
}
