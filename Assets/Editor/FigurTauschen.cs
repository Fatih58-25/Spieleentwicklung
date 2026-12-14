#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FigurTauschen
{
    const string Figur = "Assets/Adventure_Character/Prefabs/Man_03.prefab";

    [MenuItem("Spiel/12 Spielerfigur Man_03 einsetzen")]
    public static void Tauschen()
    {
        var spieler = GameObject.FindGameObjectWithTag("Player");
        if (spieler == null) throw new System.Exception("Kein Objekt mit dem Tag Player in der Szene.");
        var animator = spieler.GetComponent<Animator>();
        var vorlage = AssetDatabase.LoadAssetAtPath<GameObject>(Figur);
        var avatar = vorlage.GetComponentInChildren<Animator>().avatar;
        if (animator.avatar == avatar) return;

        if (PrefabUtility.IsPartOfPrefabInstance(spieler))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(spieler), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        var knochen = new Dictionary<Transform, HumanBodyBones>();
        for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
        {
            var t = animator.GetBoneTransform(b);
            if (t != null) knochen[t] = b;
        }
        var alt = spieler.transform.Cast<Transform>()
            .Where(c => c.GetComponent<SkinnedMeshRenderer>() != null || knochen.Keys.Any(k => k.IsChildOf(c))).ToList();

        var anhang = new List<(Transform ding, HumanBodyBones ziel, Vector3 versatz, Quaternion dreh)>();
        foreach (var t in spieler.GetComponentsInChildren<Transform>(true))
        {
            if (t.parent == null || !t.parent.name.StartsWith("mixamorig") || t.name.StartsWith("mixamorig")) continue;
            if (t.name == "SchwertHalter" || t.name == "RueckenHalter") continue;
            var p = t.parent;
            while (p != spieler.transform && !knochen.ContainsKey(p)) p = p.parent;
            if (p == spieler.transform) continue;
            anhang.Add((t, knochen[p], t.position - p.position, t.rotation));
        }

        var neu = Object.Instantiate(vorlage, spieler.transform.position, spieler.transform.rotation);
        int stelle = 0;
        foreach (var kind in neu.transform.Cast<Transform>().ToList())
        {
            kind.SetParent(spieler.transform, false);
            kind.SetSiblingIndex(stelle++);
        }
        Object.DestroyImmediate(neu);

        foreach (var a in anhang) a.ding.SetParent(spieler.transform, true);
        foreach (var a in alt) Object.DestroyImmediate(a.gameObject);
        animator.avatar = avatar;
        animator.Rebind();

        foreach (var a in anhang)
        {
            var ziel = animator.GetBoneTransform(a.ziel);
            if (ziel == null) continue;
            a.ding.position = ziel.position + a.versatz;
            a.ding.rotation = a.dreh;
            a.ding.SetParent(ziel, true);
            Debug.Log("Spiel: " + a.ding.name + " haengt jetzt an " + ziel.name);
        }
        EditorUtility.SetDirty(animator);
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Spiel: Spielerfigur ist jetzt " + vorlage.name + ".");
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/TEST SCENE.unity", OpenSceneMode.Single);
        Tauschen();
        FaehigkeitenEinrichten.Einrichten();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }
}
#endif
