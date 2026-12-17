#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SchlachtEinrichten
{
    const string Ordner = "Assets/Spiel/Verbuendete";
    const string Quelle = "Assets/Survivalist/Prefab/";
    const string Stoffe = "Assets/Survivalist/Materials URP/URP_";
    const string Gewehr = "Assets/Spiel/Waffen/Modelle/M4.prefab";

    [MenuItem("Spiel/23 Verbuendete und Schlacht einrichten")]
    public static void Einrichten()
    {
        if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets/Spiel", "Verbuendete");
        FrauEinrichten.Verkleinern("Assets/Survivalist");
        var steuerung = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Spiel/Roboter/Trooper.controller");

        var test = EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        EditorSceneManager.OpenScene("Assets/Scenes/Slum.unity", OpenSceneMode.Additive);

        var kaempfer = Enumerable.Range(1, 4).Select(i => Kaempfer(i, steuerung)).ToArray();
        var alle = Object.FindObjectsByType<Waechter>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(w => w.name).ToList();
        var trooper = alle.First(w => w.waffe != null && w.waffe.gewehr != null && w.animator.avatar.isHuman);
        var bestie = alle.First(w => w.animator.runtimeAnimatorController != null && w.animator.runtimeAnimatorController.name == "Beast");
        var feinde = new[] { Feind(bestie, "Feind_Bestie"), Feind(trooper, "Feind_Trooper") };

        EditorSceneManager.CloseScene(SceneManager.GetSceneByPath("Assets/Scenes/Slum.unity"), true);
        SceneManager.SetActiveScene(test);

        var g = Object.FindObjectsByType<Geschichte>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
        var alt = test.GetRootGameObjects().FirstOrDefault(o => o.name == "Schlacht");
        if (alt != null) Object.DestroyImmediate(alt);
        var ort = new GameObject("Schlacht");
        ort.transform.position = g.treffpunkt.position + new Vector3(0f, 0f, 1f);
        var schlacht = ort.AddComponent<Schlacht>();
        schlacht.kaempferVorlagen = kaempfer;
        schlacht.feindVorlagen = new[] { feinde[0], feinde[1], feinde[0] };
        g.schlacht = schlacht;

        var gruppe = g.rebellenGruppe.transform;
        foreach (var kind in gruppe.Cast<Transform>().Where(c => c.name.StartsWith("Verbuendeter")).ToList()) Object.DestroyImmediate(kind.gameObject);
        var mitte = Vector3.zero;
        var andere = new[] { g.mira.transform, g.tarek.transform };
        foreach (var a in andere) mitte += a.position / andere.Length;
        var zur = gruppe.position - mitte;
        zur.y = 0f;
        var quer = Vector3.Cross(Vector3.up, zur.sqrMagnitude > 0.01f ? zur.normalized : gruppe.forward);
        var orte = new[] { mitte + quer * 1.7f, mitte - quer * 1.7f, mitte + quer * 2.9f + zur.normalized * 0.8f };
        for (int i = 0; i < orte.Length; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(kaempfer[i], test);
            go.name = "Verbuendeter_" + (i + 1);
            go.transform.SetParent(gruppe, true);
            var p = orte[i];
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = h.point.y;
            var hin = gruppe.position - p;
            hin.y = 0f;
            go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(hin.sqrMagnitude > 0.01f ? hin : Vector3.forward));
            if (i == 0) g.falk = go.transform;
        }

        EditorUtility.SetDirty(g);
        EditorSceneManager.MarkSceneDirty(test);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Verbuendete und Schlacht eingerichtet, Treffpunkt " + ort.transform.position.ToString("F1") + ", Gruppe " + gruppe.position.ToString("F1"));
    }

    public static void Batch()
    {
        Einrichten();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
    }

    static GameObject Kaempfer(int nummer, AnimatorController steuerung)
    {
        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Quelle + "Survivalist (" + nummer + ").prefab"));
        go.name = "Kaempfer_" + nummer;
        foreach (var k in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(k);
        foreach (var k in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
        foreach (var k in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(k);
        var haende = go.transform.Find("FPS_HANDS");
        if (haende != null) Object.DestroyImmediate(haende.gameObject);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterials = r.sharedMaterials.Select(m =>
            {
                if (m == null || m.name.StartsWith("URP_")) return m;
                var neu = AssetDatabase.LoadAssetAtPath<Material>(Stoffe + m.name + ".mat");
                if (neu == null) Debug.LogWarning("Spiel: kein URP-Material fuer " + m.name);
                return neu != null ? neu : m;
            }).ToArray();
            if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = false;
        }
        var animator = go.GetComponent<Animator>();
        animator.runtimeAnimatorController = steuerung;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        var huelle = new GameObject(go.name);
        go.transform.SetParent(huelle.transform, false);
        go.name = "Figur";
        huelle.transform.localScale = Vector3.one * (1.85f / 1.96f);
        var waffe = RoboterEinrichten.Waffe(huelle);
        waffe.selbststaendig = false;
        var gewehr = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Gewehr), huelle.transform).transform;
        gewehr.name = "Gewehr";
        gewehr.localPosition = new Vector3(0.25f, 1.1f, 0.2f);
        var muendung = new GameObject("Muendung").transform;
        muendung.SetParent(gewehr, false);
        muendung.localPosition = new Vector3(0f, 0.088f, 0.555f);
        waffe.gewehr = gewehr;
        waffe.muendung = muendung;
        var vorlage = PrefabUtility.SaveAsPrefabAsset(huelle, Ordner + "/Kaempfer_" + nummer + ".prefab");
        Object.DestroyImmediate(huelle);
        return vorlage;
    }

    static GameObject Feind(Waechter w, string name)
    {
        var go = Object.Instantiate(w.gameObject);
        go.name = name;
        go.SetActive(true);
        if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.localScale = w.transform.lossyScale;
        foreach (var skript in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (skript is Waechter) Object.DestroyImmediate(skript);
        foreach (var skript in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (skript is EnemyHitReceiver || skript is Lichtschwert) Object.DestroyImmediate(skript);
        foreach (var k in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(k);
        var strahl = go.transform.Find("Strahl");
        if (strahl != null) Object.DestroyImmediate(strahl.gameObject);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        var waffe = go.GetComponent<RoboterWaffe>();
        if (waffe != null) waffe.selbststaendig = false;
        var vorlage = PrefabUtility.SaveAsPrefabAsset(go, Ordner + "/" + name + ".prefab");
        Object.DestroyImmediate(go);
        return vorlage;
    }
}
#endif
