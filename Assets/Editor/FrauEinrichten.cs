#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class FrauEinrichten
{
    const string Modell = "Assets/RFA/URP/Models/RFA_Model.fbx";
    const string Ordner = "Assets/Spiel/Wahl";
    const string Vorlage = Ordner + "/Frau.prefab";
    const string Szene = "Assets/Scenes/TEST SCENE.unity";
    const string Ruhe = "Assets/RFA/Common/Animations";

    [MenuItem("Spiel/22 Spielerin einrichten")]
    public static void Einrichten()
    {
        if (!AssetDatabase.IsValidFolder(Ordner)) AssetDatabase.CreateFolder("Assets/Spiel", "Wahl");
        var import = (ModelImporter)AssetImporter.GetAtPath(Modell);
        if (import.animationType != ModelImporterAnimationType.Human)
        {
            import.animationType = ModelImporterAnimationType.Human;
            import.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            import.SaveAndReimport();
        }
        Verkleinern("Assets/RFA");

        var szene = SceneManager.GetActiveScene();
        if (szene.path != Szene) szene = EditorSceneManager.OpenScene(Szene, OpenSceneMode.Single);

        var roh = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Modell));
        roh.name = "Frau";
        var an = roh.GetComponent<Animator>();
        if (an == null || an.avatar == null || !an.avatar.isHuman) throw new System.Exception("RFA-Modell ist nicht humanoid.");
        an.runtimeAnimatorController = null;
        an.applyRootMotion = false;
        foreach (var r in roh.GetComponentsInChildren<Renderer>(true))
            Debug.Log("Spiel: Frau-Netz " + r.name + " [" + string.Join(",", r.sharedMaterials.Select(m => m == null ? "-" : m.name + ":" + m.shader.name)) + "]");
        foreach (var c in roh.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var r in roh.GetComponentsInChildren<Renderer>(true))
            if (r.name == "Sword" || r.name == "Dagger") r.gameObject.SetActive(false);
        var vorlage = PrefabUtility.SaveAsPrefabAsset(roh, Vorlage);
        Object.DestroyImmediate(roh);

        var spieler = GameObject.FindGameObjectWithTag("Player");
        var figur = spieler.GetComponent<FrauFigur>();
        if (figur == null) figur = spieler.AddComponent<FrauFigur>();
        figur.vorlage = vorlage;

        var mann = Object.Instantiate(spieler, new Vector3(0f, -500f, 0f), Quaternion.identity);
        foreach (var name in new[] { "Ruestung", "Energieschild", "Taschenlampe" })
        {
            var t = mann.transform.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        foreach (var t in mann.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && (t.name == "SchwertHalter" || t.name == "RueckenHalter")) Object.DestroyImmediate(t.gameObject);
        foreach (var r in mann.GetComponentsInChildren<Renderer>(true))
            if (!(r is SkinnedMeshRenderer)) r.enabled = false;
        figur.bildMann = Bild(mann, Ordner + "/bild_mann.png");
        Object.DestroyImmediate(mann);

        var frau = (GameObject)Object.Instantiate(vorlage, new Vector3(0f, -500f, 0f), Quaternion.identity);
        figur.bildFrau = Bild(frau, Ordner + "/bild_frau.png");
        Object.DestroyImmediate(frau);

        EditorUtility.SetDirty(figur);
        EditorSceneManager.MarkSceneDirty(szene);
        AssetDatabase.SaveAssets();
        Debug.Log("Spiel: Spielerin eingerichtet.");
    }

    public static void Batch()
    {
        Einrichten();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
    }

    public static void Verkleinern(string ordner)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ordner }))
        {
            var bild = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (bild == null || bild.maxTextureSize <= 1024) continue;
            bild.maxTextureSize = 1024;
            bild.SaveAndReimport();
        }
    }

    static Texture2D Bild(GameObject figur, string pfad)
    {
        var an = figur.GetComponent<Animator>();
        var ruhe = AssetDatabase.FindAssets("t:AnimationClip Idle", new[] { "Assets/Starter Assets" })
            .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g))).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == "Idle");
        if (ruhe != null)
        {
            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(figur, ruhe, 0f);
            AnimationMode.EndSampling();
        }
        figur.transform.rotation = Quaternion.Euler(0f, 165f, 0f);

        var licht = new GameObject("Licht").AddComponent<Light>();
        licht.type = LightType.Directional;
        licht.intensity = 1.3f;
        licht.transform.rotation = Quaternion.Euler(35f, 20f, 0f);
        var auge = new GameObject("Auge").AddComponent<Camera>();
        auge.clearFlags = CameraClearFlags.SolidColor;
        auge.backgroundColor = new Color(0.09f, 0.11f, 0.16f, 1f);
        auge.fieldOfView = 24f;
        auge.nearClipPlane = 0.1f;
        auge.farClipPlane = 20f;
        float weg = 1.02f / Mathf.Tan(auge.fieldOfView * 0.5f * Mathf.Deg2Rad);
        auge.transform.position = figur.transform.position + new Vector3(0f, 0.94f, -weg);

        var ziel = new RenderTexture(440, 660, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var anfrage = new RenderPipeline.StandardRequest { destination = ziel };
        RenderPipeline.SubmitRenderRequest(auge, anfrage);
        var alt = RenderTexture.active;
        RenderTexture.active = ziel;
        var tex = new Texture2D(440, 660, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0f, 0f, 440f, 660f), 0, 0);
        tex.Apply();
        RenderTexture.active = alt;
        File.WriteAllBytes(pfad, tex.EncodeToPNG());
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(ziel);
        Object.DestroyImmediate(auge.gameObject);
        Object.DestroyImmediate(licht.gameObject);
        AssetDatabase.ImportAsset(pfad);
        var einfuhr = (TextureImporter)AssetImporter.GetAtPath(pfad);
        einfuhr.npotScale = TextureImporterNPOTScale.None;
        einfuhr.mipmapEnabled = false;
        einfuhr.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(pfad);
    }
}
#endif
