#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Menú: PatrolScrap > Configurar piezas de chatarra
// 1) Crea los materiales URP "PS_..." en Assets/Materiales/Chatarra y los asigna a cada .fbx de Assets/Arte.
// 2) Asigna cada modelo al campo "Prefab Pieza" de su MaterialChatarra (y crea el asset si no existe).
// Se puede ejecutar varias veces: actualiza en vez de duplicar.
public static class ConfigurarPiezasChatarra
{
    private const string CarpetaArte = "Assets/Arte";
    private const string CarpetaMateriales = "Assets/Materiales";
    private const string CarpetaPS = "Assets/Materiales/Chatarra";
    private const float TamanoPieza = 0.8f;

    // Materiales de los .fbx: color (como en Blender), metálico, brillo (smoothness)
    private class DefMat
    {
        public Color Color; public float Metalico; public float Brillo; public float Alfa = 1f;
        public DefMat(float r, float g, float b, float metalico, float brillo, float alfa = 1f)
        { Color = new Color(r, g, b).gamma; Metalico = metalico; Brillo = brillo; Alfa = alfa; }
    }

    private static readonly Dictionary<string, DefMat> Mats = new Dictionary<string, DefMat>
    {
        { "PS_Cobre",          new DefMat(0.80f, 0.42f, 0.25f, 1.0f, 0.65f) },
        { "PS_Hierro",         new DefMat(0.30f, 0.31f, 0.33f, 1.0f, 0.45f) },
        { "PS_Hierro_Oxidado", new DefMat(0.45f, 0.22f, 0.12f, 0.5f, 0.20f) },
        { "PS_Acero",          new DefMat(0.62f, 0.64f, 0.67f, 1.0f, 0.70f) },
        { "PS_Aluminio",       new DefMat(0.78f, 0.80f, 0.82f, 1.0f, 0.60f) },
        { "PS_Laton",          new DefMat(0.76f, 0.60f, 0.25f, 1.0f, 0.62f) },
        { "PS_Oro",            new DefMat(0.95f, 0.74f, 0.25f, 1.0f, 0.72f) },
        { "PS_Goma",           new DefMat(0.07f, 0.07f, 0.08f, 0.0f, 0.08f) },
        { "PS_Plastico_Azul",  new DefMat(0.18f, 0.38f, 0.62f, 0.0f, 0.45f) },
        { "PS_Cristal",        new DefMat(0.60f, 0.80f, 0.85f, 0.0f, 0.90f, 0.45f) },
        { "PS_Madera_Seca",    new DefMat(0.50f, 0.37f, 0.24f, 0.0f, 0.15f) },
        { "PS_Pintura_Roja",   new DefMat(0.65f, 0.16f, 0.10f, 0.2f, 0.40f) },
    };

    // fbx -> asset MaterialChatarra. Los tres primeros ya existen en tu proyecto.
    private class DefPieza
    {
        public string Fbx, Asset, Nombre; public Color Color; public int Valor, Espacio;
        public DefPieza(string fbx, string asset, string nombre, Color color, int valor, int espacio)
        { Fbx = fbx; Asset = asset; Nombre = nombre; Color = color; Valor = valor; Espacio = espacio; }
    }

    private static readonly DefPieza[] Piezas =
    {
        new DefPieza("Pieza_Cobre",     "Material_Cobre",     "Cobre",    new Color(1f, 0.647f, 0f), 25, 1),
        new DefPieza("Pieza_Goma",      "Material_Goma",      "Goma",     Color.black, 5, 2),
        new DefPieza("Pieza_Hierro",    "Material_Metal",     "Metal",    new Color(0.5f, 0.5f, 0.5f), 10, 1),
        new DefPieza("Pieza_Acero",     "Material_Acero",     "Acero",    new Color(0.62f, 0.64f, 0.67f), 15, 1),
        new DefPieza("Pieza_Aluminio",  "Material_Aluminio",  "Aluminio", new Color(0.78f, 0.80f, 0.82f), 12, 1),
        new DefPieza("Pieza_Laton",     "Material_Laton",     "Latón",    new Color(0.76f, 0.60f, 0.25f), 30, 1),
        new DefPieza("Pieza_Oro",       "Material_Oro",       "Oro",      new Color(0.95f, 0.74f, 0.25f), 120, 1),
        new DefPieza("Pieza_Plastico",  "Material_Plastico",  "Plástico", new Color(0.18f, 0.38f, 0.62f), 6, 2),
        new DefPieza("Pieza_Cristal",   "Material_Cristal",   "Cristal",  new Color(0.60f, 0.80f, 0.85f), 8, 1),
        new DefPieza("Pieza_Madera",    "Material_Madera",    "Madera",   new Color(0.50f, 0.37f, 0.24f), 4, 2),
    };

    [MenuItem("PatrolScrap/Configurar piezas de chatarra")]
    public static void Configurar()
    {
        AsegurarCarpeta(CarpetaMateriales);
        AsegurarCarpeta(CarpetaPS);

        var informe = new List<string>();
        Dictionary<string, Material> materiales = CrearMateriales();

        foreach (DefPieza def in Piezas)
        {
            string rutaFbx = CarpetaArte + "/" + def.Fbx + ".fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(rutaFbx) == null)
            {
                informe.Add("FALTA " + def.Fbx + ".fbx en " + CarpetaArte + " (se salta)");
                continue;
            }

            AsignarMateriales(rutaFbx, materiales);

            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(rutaFbx);
            MaterialChatarra tipo = ObtenerOCrearTipo(def, out bool nuevo);
            var so = new SerializedObject(tipo);
            so.FindProperty("_prefabPieza").objectReferenceValue = modelo;
            so.FindProperty("_tamanoPieza").floatValue = TamanoPieza;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tipo);

            informe.Add((nuevo ? "CREADO  " : "OK      ") + def.Asset + "  <-  " + def.Fbx + ".fbx");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Piezas de chatarra configuradas:\n" + string.Join("\n", informe));
    }

    private static Dictionary<string, Material> CrearMateriales()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var resultado = new Dictionary<string, Material>();

        foreach (KeyValuePair<string, DefMat> par in Mats)
        {
            string ruta = CarpetaPS + "/" + par.Key + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, ruta);
            }

            DefMat d = par.Value;
            Color color = d.Color; color.a = d.Alfa;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", d.Metalico);
            mat.SetFloat("_Smoothness", d.Brillo);

            if (d.Alfa < 1f) PonerTransparente(mat);
            EditorUtility.SetDirty(mat);
            resultado[par.Key] = mat;
        }
        return resultado;
    }

    private static void PonerTransparente(Material mat)
    {
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetShaderPassEnabled("ShadowCaster", false);
    }

    private static void AsignarMateriales(string rutaFbx, Dictionary<string, Material> materiales)
    {
        var importador = AssetImporter.GetAtPath(rutaFbx) as ModelImporter;
        if (importador == null) return;

        // Nombres de los materiales que trae el .fbx (los de Blender)
        var embebidos = AssetDatabase.LoadAllAssetsAtPath(rutaFbx).OfType<Material>()
            .Select(m => m.name).Distinct().ToList();

        foreach (string nombre in embebidos)
        {
            if (!materiales.TryGetValue(nombre, out Material nuestro)) continue;
            importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nombre), nuestro);
        }

        importador.globalScale = 1f;
        importador.importCameras = false;   // los fbx de Blender traen camara y luz: fuera
        importador.importLights = false;
        importador.SaveAndReimport();
    }

    private static MaterialChatarra ObtenerOCrearTipo(DefPieza def, out bool nuevo)
    {
        string ruta = CarpetaMateriales + "/" + def.Asset + ".asset";
        MaterialChatarra tipo = AssetDatabase.LoadAssetAtPath<MaterialChatarra>(ruta);
        nuevo = tipo == null;
        if (nuevo)
        {
            tipo = ScriptableObject.CreateInstance<MaterialChatarra>();
            AssetDatabase.CreateAsset(tipo, ruta);

            var so = new SerializedObject(tipo);
            so.FindProperty("_nombre").stringValue = def.Nombre;
            so.FindProperty("_color").colorValue = def.Color;
            so.FindProperty("_valorBase").intValue = def.Valor;
            so.FindProperty("_espacio").intValue = def.Espacio;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return tipo;
    }

    private static void AsegurarCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        AsegurarCarpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
#endif
