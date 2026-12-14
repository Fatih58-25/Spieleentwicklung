#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FreundEinrichten
{
    const string Name = "Freund";
    const string SteuerungPfad = "Assets/Spiel/Haus/Freund.controller";

    public static void Entfernen(Scene szene)
    {
        var alt = szene.GetRootGameObjects().FirstOrDefault(g => g.name == Name);
        if (alt != null) Object.DestroyImmediate(alt);
    }

    public static void Setzen(Scene szene, Vector3 ort, Quaternion dreh, Transform vorDerTuer, Transform drinnenPlatz)
    {
        var quelle = Object.FindObjectsByType<Bewohner>(FindObjectsSortMode.None)
            .Where(b => b.animator != null && b.GetComponent<Rebell>() == null)
            .OrderBy(b => b.name)
            .FirstOrDefault(b => b.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name.Contains("csl") && r.name.Contains("00m")));
        if (quelle == null) throw new System.Exception("Keine passende Figur für den Freund gefunden.");

        var wurzel = new GameObject(Name);
        SceneManager.MoveGameObjectToScene(wurzel, szene);
        wurzel.layer = 2;
        wurzel.transform.SetPositionAndRotation(ort, dreh);

        var figur = Object.Instantiate(quelle.animator.gameObject);
        figur.name = "Figur";
        SceneManager.MoveGameObjectToScene(figur, szene);
        figur.transform.SetParent(wurzel.transform, false);
        figur.transform.localPosition = Vector3.zero;
        figur.transform.localRotation = Quaternion.identity;
        foreach (var r in figur.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        var animator = figur.GetComponent<Animator>();
        animator.enabled = true;
        animator.runtimeAnimatorController = Steuerung();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        var koerper = wurzel.AddComponent<CharacterController>();
        koerper.center = new Vector3(0f, 0.92f, 0f);
        koerper.height = 1.8f;
        koerper.radius = 0.28f;
        koerper.stepOffset = 0.45f;
        koerper.slopeLimit = 50f;
        var feld = wurzel.AddComponent<SphereCollider>();
        feld.isTrigger = true;
        feld.center = new Vector3(0f, 1f, 0f);
        feld.radius = 1.8f;

        var freund = wurzel.AddComponent<Freund>();
        freund.animator = animator;
        freund.vorDerTuer = vorDerTuer;
        freund.drinnenPlatz = drinnenPlatz;
        var marke = wurzel.AddComponent<KartenZiel>();
        marke.titel = freund.vorname;
        marke.farbe = new Color(0.45f, 1f, 0.55f);
        Debug.Log("Spiel: Freund " + freund.vorname + " nach Vorlage " + quelle.name + " bei " + ort.ToString("F1"));
    }

    static AnimatorController Steuerung()
    {
        AssetDatabase.DeleteAsset(SteuerungPfad);
        var c = AnimatorController.CreateAnimatorControllerAtPath(SteuerungPfad);
        c.AddParameter("Tempo", AnimatorControllerParameterType.Float);
        c.AddParameter("Reden", AnimatorControllerParameterType.Bool);
        var laufen = c.CreateBlendTreeInController("Laufen", out BlendTree baum, 0);
        baum.blendType = BlendTreeType.Simple1D;
        baum.blendParameter = "Tempo";
        baum.useAutomaticThresholds = false;
        baum.AddChild(KampfEinrichten.Ual1("Idle_Loop"), 0f);
        baum.AddChild(KampfEinrichten.Ual1("Walk_Loop"), 1.8f);
        baum.AddChild(KampfEinrichten.Ual1("Jog_Fwd_Loop"), 4.5f);
        baum.AddChild(KampfEinrichten.Ual1("Sprint_Loop"), 8f);
        var automat = c.layers[0].stateMachine;
        var reden = automat.AddState("Reden");
        reden.motion = KampfEinrichten.Ual1("Idle_Talking_Loop");
        automat.defaultState = laufen;
        var hin = laufen.AddTransition(reden);
        hin.hasExitTime = false;
        hin.duration = 0.2f;
        hin.AddCondition(AnimatorConditionMode.If, 0f, "Reden");
        hin.AddCondition(AnimatorConditionMode.Less, 0.3f, "Tempo");
        var zurueck = reden.AddTransition(laufen);
        zurueck.hasExitTime = false;
        zurueck.duration = 0.2f;
        zurueck.AddCondition(AnimatorConditionMode.IfNot, 0f, "Reden");
        var los = reden.AddTransition(laufen);
        los.hasExitTime = false;
        los.duration = 0.2f;
        los.AddCondition(AnimatorConditionMode.Greater, 0.3f, "Tempo");
        return c;
    }
}
#endif
