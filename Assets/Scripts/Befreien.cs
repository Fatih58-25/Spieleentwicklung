using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class Befreien : MonoBehaviour
{
    readonly List<Vector3> spur = new List<Vector3>();
    CharacterController controller;
    PlayerMovement bewegung;
    Vector3 start;
    float naechsteMessung;
    float letzterDruck = -100f;
    int stufe;
    GUIStyle ecke;
    Vector3? raumStart;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        bewegung = GetComponent<PlayerMovement>();
        start = transform.position;
    }

    void Update()
    {
        if (Time.time >= naechsteMessung)
        {
            naechsteMessung = Time.time + 0.5f;
            Merken();
        }
        if (transform.position.y < -15f) Zurueck();
        var tasten = Keyboard.current;
        if (tasten == null || !Tasten.Gedrueckt(Tasten.Aktion.Befreien)) return;
        if (InteraktionsZone.GlobalGesperrt || (bewegung != null && bewegung.gesperrt)) return;
        Zurueck();
    }

    void Merken()
    {
        if (!controller.enabled || !controller.isGrounded) return;
        if (!Physics.Raycast(transform.position + Vector3.up, Vector3.down, out var boden, 2.5f, ~0, QueryTriggerInteraction.Ignore)) return;
        if (boden.collider.GetComponentInParent<FabrikBahn>() != null || boden.collider.GetComponentInParent<ZugSystem>() != null || boden.collider.GetComponentInParent<AufzugSystem>() != null) return;
        if (spur.Count > 0 && Vector3.Distance(spur[spur.Count - 1], transform.position) < 3f) return;
        spur.Add(transform.position);
        if (spur.Count > 80) spur.RemoveAt(0);
    }

    public void Ortswechsel(Vector3? raum)
    {
        raumStart = raum;
        spur.Clear();
        stufe = 0;
    }

    public void Zurueck()
    {
        if (raumStart.HasValue)
        {
            Versetzen(raumStart.Value);
            return;
        }
        if (Time.time - letzterDruck > 8f) stufe = 0;
        letzterDruck = Time.time;
        stufe++;
        float weite = stufe * 8f;
        for (int i = spur.Count - 1; i >= 0; i--)
        {
            if (Vector3.Distance(spur[i], transform.position) < weite) continue;
            var ziel = spur[i];
            spur.RemoveRange(i + 1, spur.Count - i - 1);
            Versetzen(ziel);
            return;
        }
        spur.Clear();
        Versetzen(start);
    }

    void Versetzen(Vector3 ziel)
    {
        InteraktionsZone.AlleVerlassen();
        controller.enabled = false;
        transform.position = ziel + Vector3.up * 0.3f;
        controller.enabled = true;
        if (bewegung != null) bewegung.FallStoppen();
    }

    void OnGUI()
    {
        if (InteraktionsZone.GlobalGesperrt) return;
        if (ecke == null)
        {
            ecke = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 18 };
            ecke.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(Screen.width - 260f, Screen.height - 104f, 240f, 30f), "[U] Befreien", ecke);
    }
}
