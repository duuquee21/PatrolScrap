using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menú: PatrolScrap > Configurar HUD de conducción
// - Cambia GasolinaUI e InventarioUI por el nuevo HudConduccion (velocímetro, gasolina, turbo y maletero).
// - Prepara los sprites de Assets/Resources/UI_Conduccion/ (si los has generado con IA): Sprite 2D y bordes 9-slice.
// Se puede ejecutar varias veces sin duplicar nada.
public static class ConfigurarHudConduccion
{
    private const string CarpetaSprites = "Assets/Resources/UI_Conduccion";

    // Nombre del sprite -> los que se estiran en 9 trozos
    private static readonly string[] Estirables = { "Panel", "Casilla", "BarraMarco" };
    private static readonly string[] Sprites =
    {
        "Panel", "Casilla", "BarraMarco", "Velocimetro", "Aguja", "IconoGasolina", "IconoTurbo", "IconoMaletero"
    };

    [MenuItem("PatrolScrap/Configurar HUD de conducción")]
    public static void Configurar()
    {
        PrepararSprites();

        GasolinaUI[] gasolinas = Object.FindObjectsByType<GasolinaUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        InventarioUI[] inventarios = Object.FindObjectsByType<InventarioUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        HudConduccion[] existentes = Object.FindObjectsByType<HudConduccion>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        MotorCoche motor = Object.FindFirstObjectByType<MotorCoche>();
        GasolinaCoche gasolina = Object.FindFirstObjectByType<GasolinaCoche>();
        InventarioCoche inventario = Object.FindFirstObjectByType<InventarioCoche>();

        if (motor == null)
        {
            Debug.LogError("HUD: no encuentro ningún MotorCoche en la escena abierta. Abre la escena 'Lab' y vuelve a ejecutarlo.");
            return;
        }

        // Dónde poner el HUD: donde ya hay uno, o en el objeto de la UI de gasolina, o uno nuevo
        HudConduccion hud;
        if (existentes.Length > 0)
        {
            hud = existentes[0];
        }
        else
        {
            GameObject anfitrion = gasolinas.Length > 0 ? gasolinas[0].gameObject : new GameObject("HUD_Conduccion");
            if (gasolinas.Length == 0) Undo.RegisterCreatedObjectUndo(anfitrion, "HUD de conducción");
            hud = Undo.AddComponent<HudConduccion>(anfitrion);
        }

        SerializedObject so = new SerializedObject(hud);
        Asignar(so, "_motor", motor);
        Asignar(so, "_gasolina", gasolina);
        Asignar(so, "_inventario", inventario);
        Asignar(so, "_cuerpo", motor.GetComponent<Rigidbody>());
        so.ApplyModifiedProperties();

        int quitados = 0;
        foreach (GasolinaUI g in gasolinas) { Undo.DestroyObjectImmediate(g); quitados++; }
        foreach (InventarioUI i in inventarios) { Undo.DestroyObjectImmediate(i); quitados++; }

        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);

        Debug.Log("HUD de conducción: listo en '" + hud.gameObject.name + "'. Quitadas " + quitados +
                  " UI antiguas. Guarda la escena (Ctrl+S) y dale al Play." +
                  (gasolina == null ? "\n  AVISO: no hay GasolinaCoche en la escena, la barra de gasolina saldrá vacía." : "") +
                  (inventario == null ? "\n  AVISO: no hay InventarioCoche en la escena, el maletero no saldrá." : ""));
    }

    private static void Asignar(SerializedObject so, string campo, Object valor)
    {
        SerializedProperty p = so.FindProperty(campo);
        if (p == null) { Debug.LogWarning("HUD: no existe el campo " + campo); return; }
        p.objectReferenceValue = valor;
    }

    // Los PNG que metas en Resources/UI_Conduccion se convierten en Sprites sin que tengas que tocar el Inspector
    private static void PrepararSprites()
    {
        if (!AssetDatabase.IsValidFolder(CarpetaSprites))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateFolder("Assets/Resources", "UI_Conduccion");
            Debug.Log("HUD: creada la carpeta " + CarpetaSprites + ". Mete ahí los PNG generados (Panel, Casilla, BarraMarco, Velocimetro, Aguja, IconoGasolina, IconoTurbo, IconoMaletero). Son opcionales.");
            return;
        }

        int hechos = 0;
        foreach (string nombre in Sprites)
        {
            string ruta = CarpetaSprites + "/" + nombre + ".png";
            TextureImporter imp = AssetImporter.GetAtPath(ruta) as TextureImporter;
            if (imp == null) continue;

            bool cambiado = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; cambiado = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; cambiado = true; }
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; cambiado = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; cambiado = true; }
            if (imp.maxTextureSize < 2048) { imp.maxTextureSize = 2048; cambiado = true; }

            if (System.Array.IndexOf(Estirables, nombre) >= 0 && imp.spriteBorder == Vector4.zero)
            {
                // Borde por defecto: un 30 % del lado menor. Se puede afinar luego en el Sprite Editor.
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
                if (tex == null) continue;
                float b = Mathf.Min(tex.width, tex.height) * (nombre == "BarraMarco" ? 0.35f : 0.30f);
                imp.spriteBorder = new Vector4(b, b, b, b);
                cambiado = true;
            }

            if (cambiado)
            {
                imp.SaveAndReimport();
                hechos++;
            }
        }

        if (hechos > 0) Debug.Log("HUD: preparados " + hechos + " sprites de " + CarpetaSprites + ".");
    }
}
