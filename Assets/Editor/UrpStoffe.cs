#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class UrpStoffe
{
    public static int Umwandeln(string ordner)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var teilchen = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        int zahl = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { ordner }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null) continue;
            string s = m.shader.name;
            if (s.StartsWith("Universal Render Pipeline") || s.StartsWith("Skybox/")) continue;
            if (s.Contains("Particles"))
            {
                var bild = Bild(m, "_MainTex");
                m.shader = teilchen;
                m.SetTexture("_BaseMap", bild);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", s.Contains("Additive") ? 2f : 0f);
                Durchsichtig(m, s.Contains("Additive") ? BlendMode.One : BlendMode.OneMinusSrcAlpha);
            }
            else Ersetzen(m, lit, s);
            EditorUtility.SetDirty(m);
            zahl++;
        }
        AssetDatabase.SaveAssets();
        return zahl;
    }

    static Texture Bild(Material m, string name)
    {
        return m.HasProperty(name) ? m.GetTexture(name) : null;
    }

    static void Ersetzen(Material m, Shader lit, string alt)
    {
        var haupt = Bild(m, "_MainTex");
        var masse = haupt != null ? m.GetTextureScale("_MainTex") : Vector2.one;
        var versatz = haupt != null ? m.GetTextureOffset("_MainTex") : Vector2.zero;
        var farbe = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
        var normal = Bild(m, "_BumpMap");
        var metall = Bild(m, "_MetallicGlossMap");
        var verdeckt = Bild(m, "_OcclusionMap");
        var leucht = Bild(m, "_EmissionMap");
        var leuchtFarbe = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
        bool leuchtet = m.IsKeywordEnabled("_EMISSION");
        if (metall == null) metall = Bild(m, "_Spc");
        if (verdeckt == null) verdeckt = Bild(m, "_AO");
        if (alt.Contains("Water")) farbe = new Color(0.08f, 0.13f, 0.13f, 1f);
        float metallWert = alt == "Standard" && m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
        float glatt = alt == "Standard" && m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.15f;
        float art = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
        bool ausschnitt = art == 1f || alt.Contains("Cutout") || alt.Contains("Leaves");
        float grenze = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.4f;

        m.shader = lit;
        m.SetTexture("_BaseMap", haupt);
        m.SetTextureScale("_BaseMap", masse);
        m.SetTextureOffset("_BaseMap", versatz);
        farbe.a = art >= 2f ? farbe.a : 1f;
        m.SetColor("_BaseColor", farbe);
        m.SetTexture("_BumpMap", normal);
        if (normal != null) m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", metall);
        if (metall != null) m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Metallic", metallWert);
        m.SetFloat("_Smoothness", metall != null ? 0.5f : Mathf.Min(glatt, 0.45f));
        m.SetTexture("_OcclusionMap", verdeckt);
        if (verdeckt != null) m.EnableKeyword("_OCCLUSIONMAP");
        if (leuchtet)
        {
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", leucht);
            m.SetColor("_EmissionColor", leuchtFarbe);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        if (ausschnitt)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", grenze);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (art >= 2f)
        {
            m.SetFloat("_Surface", 1f);
            Durchsichtig(m, BlendMode.OneMinusSrcAlpha);
        }
        m.enableInstancing = true;
    }

    static void Durchsichtig(Material m, BlendMode ziel)
    {
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)ziel);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }
}
#endif
