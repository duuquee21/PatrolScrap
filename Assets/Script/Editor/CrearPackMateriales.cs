#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Menú: PatrolScrap > Crear pack de materiales
// Crea los materiales de chatarra que falten en Assets/Materiales.
// Los que ya existen (Cobre, Goma, Metal...) no se tocan.
public static class CrearPackMateriales
{
    private const string Carpeta = "Assets/Materiales";

    private struct Datos
    {
        public string Nombre; public Color Color; public int Valor; public int Espacio;
        public Datos(string nombre, Color color, int valor, int espacio)
        { Nombre = nombre; Color = color; Valor = valor; Espacio = espacio; }
    }

    private static readonly Datos[] Pack =
    {
        new Datos("Hierro",     new Color(0.55f, 0.32f, 0.22f),  6, 2),
        new Datos("Acero",      new Color(0.45f, 0.50f, 0.55f), 12, 2),
        new Datos("Aluminio",   new Color(0.75f, 0.78f, 0.82f), 14, 1),
        new Datos("Laton",      new Color(0.80f, 0.65f, 0.25f), 22, 1),
        new Datos("Cable",      new Color(0.20f, 0.20f, 0.24f),  9, 1),
        new Datos("Plastico",   new Color(0.30f, 0.60f, 0.85f),  3, 1),
        new Datos("Cristal",    new Color(0.60f, 0.85f, 0.80f),  5, 1),
        new Datos("Bateria",    new Color(0.85f, 0.75f, 0.20f), 30, 2),
        new Datos("Circuitos",  new Color(0.15f, 0.55f, 0.30f), 45, 1),
        new Datos("Oro",        new Color(1.00f, 0.82f, 0.25f), 120, 1),
    };

    [MenuItem("PatrolScrap/Crear pack de materiales")]
    public static void Crear()
    {
        if (!AssetDatabase.IsValidFolder(Carpeta)) AssetDatabase.CreateFolder("Assets", "Materiales");

        int creados = 0;
        foreach (Datos d in Pack)
        {
            string ruta = Carpeta + "/Material_" + d.Nombre + ".asset";
            if (AssetDatabase.LoadAssetAtPath<MaterialChatarra>(ruta) != null) continue;

            MaterialChatarra material = ScriptableObject.CreateInstance<MaterialChatarra>();
            AssetDatabase.CreateAsset(material, ruta);

            SerializedObject so = new SerializedObject(material);
            so.FindProperty("_nombre").stringValue = d.Nombre == "Laton" ? "Latón"
                                                   : d.Nombre == "Plastico" ? "Plástico"
                                                   : d.Nombre == "Bateria" ? "Batería" : d.Nombre;
            so.FindProperty("_color").colorValue = d.Color;
            so.FindProperty("_valorBase").intValue = d.Valor;
            so.FindProperty("_espacio").intValue = d.Espacio;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(material);
            creados++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Pack de materiales: " + creados + " creados, " + (Pack.Length - creados) + " ya existían.");
    }
}
#endif
