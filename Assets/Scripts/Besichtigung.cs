using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Besichtigung : MonoBehaviour
{
    public float tempo = 25f;

    CharacterController koerper;
    float gier;
    float neigung = 8f;
    float fall;
    bool laufen;
    bool bereit;
    bool wieImSpiel;

    IEnumerator Start()
    {
        koerper = GetComponent<CharacterController>();
        koerper.enabled = false;
        gier = transform.eulerAngles.y;
        neigung = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
#if UNITY_EDITOR
        foreach (var name in new[] { "Slum", "Labyrinth" })
        {
            if (SceneManager.GetSceneByName(name).isLoaded) continue;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/" + name + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
        }
#endif
        yield return null;
        var stadt = Menschenstadt.Bauen();
        var slum = SceneManager.GetSceneByName("Slum");
        if (stadt != null && slum.isLoaded)
            foreach (var g in stadt.Ersetzte(slum, true)) g.SetActive(false);
        QualitySettings.lodBias = 1f;
        bereit = true;
    }

    void LateUpdate()
    {
        var kamera = GetComponent<Camera>();
        if (kamera != null) kamera.farClipPlane = wieImSpiel ? 350f : 3500f;
    }

    void Update()
    {
        var tasten = Keyboard.current;
        var maus = Mouse.current;
        if (!bereit || tasten == null || maus == null) return;

        if (maus.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        if (tasten.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            var blick = maus.delta.ReadValue() * 0.12f;
            gier += blick.x;
            neigung = Mathf.Clamp(neigung - blick.y, -85f, 85f);
        }
        transform.rotation = Quaternion.Euler(neigung, gier, 0f);
        if (tasten.vKey.wasPressedThisFrame) wieImSpiel = !wieImSpiel;

        if (tasten.fKey.wasPressedThisFrame)
        {
            laufen = !laufen;
            koerper.enabled = laufen;
            fall = 0f;
        }

        float x = (tasten.dKey.isPressed ? 1f : 0f) - (tasten.aKey.isPressed ? 1f : 0f);
        float z = (tasten.wKey.isPressed ? 1f : 0f) - (tasten.sKey.isPressed ? 1f : 0f);
        bool schnell = tasten.leftShiftKey.isPressed;
        if (laufen)
        {
            var weg = Quaternion.Euler(0f, gier, 0f) * new Vector3(x, 0f, z).normalized * (schnell ? 14f : 5f);
            fall = koerper.isGrounded ? -2f : fall - 20f * Time.deltaTime;
            if (koerper.isGrounded && tasten.spaceKey.wasPressedThisFrame) fall = 7f;
            koerper.Move((weg + Vector3.up * fall) * Time.deltaTime);
        }
        else
        {
            float hoch = (tasten.spaceKey.isPressed ? 1f : 0f) - (tasten.leftCtrlKey.isPressed ? 1f : 0f);
            var weg = transform.rotation * new Vector3(x, 0f, z) + Vector3.up * hoch;
            transform.position += weg * tempo * (schnell ? 6f : 1f) * Time.deltaTime;
        }
    }

    void OnGUI()
    {
        GUI.color = Color.white;
        GUI.Box(new Rect(10f, 10f, 430f, 80f), "");
        GUI.Label(new Rect(20f, 14f, 420f, 22f), bereit ? "Menschenstadt: Klick = Maus fangen, Esc = loslassen" : "Die Stadt wird gebaut ...");
        GUI.Label(new Rect(20f, 32f, 420f, 22f), "WASD bewegen, Shift schnell, Leertaste hoch, Strg runter");
        GUI.Label(new Rect(20f, 68f, 420f, 22f), wieImSpiel ? "V: ganze Stadt zeigen" : "V: Sichtweite wie im Spiel (350 m)");
        GUI.Label(new Rect(20f, 50f, 420f, 22f), laufen ? "F: fliegen" : "F: zu Fuß laufen (erst knapp über eine Gasse fliegen)");
    }
}
