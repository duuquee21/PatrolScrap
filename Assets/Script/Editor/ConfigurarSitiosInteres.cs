#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menú: PatrolScrap > Configurar sitios de interés
// 1) Busca en Assets/Arte los .fbx de Docs/Modelos_Blender.md (Persona.fbx, Camello.fbx, Hito_Arco.fbx...),
//    les pone los materiales PS_..., comprueba que estén todas las piezas y crea un prefab de cada uno
//    en Assets/Prefabs/Sitios. Los que falten se quedan con el modelo provisional hecho por código.
// 2) Crea los hitos que salen del arte que ya tienes: pozo, obelisco y cabeza de estatua.
// 3) Pone el objeto "SitiosInteres" en la escena abierta, si no está, y rellena sus modelos y su botín.
// Se puede ejecutar varias veces: actualiza en vez de duplicar, y no toca los ajustes que cambies a mano.
public static class ConfigurarSitiosInteres
{
    private const string CarpetaArte = "Assets/Arte";
    private const string CarpetaPS = "Assets/Materiales/Chatarra";
    private const string CarpetaPrefabs = "Assets/Prefabs/Sitios";
    private const string PrefabCaja = "Assets/Prefabs/Caja_Destruible.prefab";
    private const string CarpetaKenney = "Assets/Arte/kenney_nature-kit/Models/FBX format";
    private const string PrefabPozo = "Assets/Free Low Poly Desert Pack/Unity Prefabs/Constructions/Flat_Well_01.prefab";
    private const string MaterialOro = "Material_Oro";

    private enum Eje { Ancho, Alto, Largo }

    private class Ficha
    {
        public string Nombre;
        public string Campo;          // campo de SitiosInteres; null en los hitos, que van en la lista
        public string Descripcion;    // solo hitos: "busca un arco de roca"
        public Eje Eje;               // medida que se comprueba
        public float Medida;          // metros
        public string[] Piezas;       // las que el juego anima u oculta
    }

    // Las medidas y las piezas son las de las fichas de Docs/Modelos_Blender.md
    private static readonly Ficha[] Fichas =
    {
        new Ficha { Nombre = "Persona", Campo = "_persona", Eje = Eje.Alto, Medida = 1.75f, Piezas = new[]
            { "Cuerpo", "Cabeza", "Brazo_I", "Brazo_D", "Mochila", "Gorro_Sombrero", "Gorro_Turbante", "Gorro_Gorra" } },
        new Ficha { Nombre = "CocheAveriado", Campo = "_cocheAveriado", Eje = Eje.Largo, Medida = 3.4f, Piezas = new[]
            { "Carroceria", "Capo", "Rueda_DI", "Rueda_DD", "Rueda_TI", "Rueda_TD", "Gancho" } },
        new Ficha { Nombre = "Camello", Campo = "_camello", Eje = Eje.Largo, Medida = 2.8f, Piezas = new[]
            { "Cuerpo", "Cuello", "Cabeza", "Cola", "Montura", "Pata_DI", "Pata_DD", "Pata_TI", "Pata_TD", "Bajo_DI", "Bajo_DD", "Bajo_TI", "Bajo_TD" } },
        new Ficha { Nombre = "Buitre", Campo = "_buitre", Eje = Eje.Ancho, Medida = 2.6f, Piezas = new[]
            { "Cuerpo", "Cabeza", "Ala_I", "Ala_D", "PuntaAla_I", "PuntaAla_D" } },
        new Ficha { Nombre = "Cofre", Campo = "_cofre", Eje = Eje.Alto, Medida = 1f, Piezas = new[]
            { "Base", "Tapa", "Oro", "MarcaX" } },
        new Ficha { Nombre = "Hito_Esqueleto", Descripcion = "un esqueleto gigante", Eje = Eje.Largo, Medida = 22f, Piezas = new string[0] },
        new Ficha { Nombre = "Hito_Avioneta", Descripcion = "una avioneta estrellada", Eje = Eje.Largo, Medida = 16f, Piezas = new string[0] },
        new Ficha { Nombre = "Hito_Arco", Descripcion = "un arco de roca", Eje = Eje.Ancho, Medida = 20f, Piezas = new string[0] },
    };

    // Materiales que se crean si no existen. Los demás PS_... ya los crean los otros menús
    private static readonly Dictionary<string, string> Colores = new Dictionary<string, string>
    {
        { "PS_Piel", "#B5794F" }, { "PS_Pelo_Camello", "#C79A62" }, { "PS_Pelo_Oscuro", "#7A5634" },
        { "PS_Pluma_Oscura", "#4A3B33" }, { "PS_Hueso_Viejo", "#C9B994" }, { "PS_Roca_Clara", "#C98F5F" },
        { "PS_Roca_Oscura", "#9C6240" }, { "PS_Pintura_Averiado", "#4FA3A0" },
    };

    [MenuItem("PatrolScrap/Configurar sitios de interés")]
    public static void Configurar()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Sal del modo Play antes de configurar los sitios de interés.");
            return;
        }

        AsegurarCarpeta(CarpetaPS);
        AsegurarCarpeta(CarpetaPrefabs);
        List<string> informe = new List<string>();
        Dictionary<string, Material> materiales = CrearMateriales();

        // 1) Los modelos de Blender
        Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        foreach (Ficha ficha in Fichas)
        {
            GameObject prefab = CrearModelo(ficha, materiales, informe);
            if (prefab != null) prefabs[ficha.Nombre] = prefab;
        }

        // 2) Los hitos con el arte que ya hay
        List<(string nombre, string descripcion, GameObject prefab)> hitos = new List<(string, string, GameObject)>();
        foreach (Ficha ficha in Fichas.Where(f => f.Campo == null))
        {
            prefabs.TryGetValue(ficha.Nombre, out GameObject prefab);
            hitos.Add((ficha.Nombre, ficha.Descripcion, prefab));
        }
        AnadirHito(hitos, "Hito_Pozo", "un pozo", PrefabPozo, 5.5f, materiales, informe);
        AnadirHito(hitos, "Hito_Obelisco", "un obelisco", CarpetaKenney + "/statue_obelisk.fbx", 11f, materiales, informe);
        AnadirHito(hitos, "Hito_Cabeza", "una cabeza de piedra", CarpetaKenney + "/statue_head.fbx", 8f, materiales, informe);

        AssetDatabase.SaveAssets();

        // 3) La escena
        ConfigurarEscena(prefabs, hitos, informe);
        Debug.Log("Sitios de interés configurados:\n" + string.Join("\n", informe));
    }

    // ---------- Modelos de Blender ----------

    private static GameObject CrearModelo(Ficha ficha, Dictionary<string, Material> materiales, List<string> informe)
    {
        string ruta = BuscarFbx(ficha.Nombre);
        if (ruta == null)
        {
            informe.Add("--  " + ficha.Nombre + ": no hay " + ficha.Nombre + ".fbx en " + CarpetaArte + ", se usa el provisional");
            return null;
        }

        bool esHito = ficha.Campo == null;
        ImportarFbx(ruta, materiales, esHito, informe);
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);

        // Raíz limpia, sin giro ni escala. El modelo va dentro, con el giro que trae el .fbx de Blender
        GameObject raiz = new GameObject(ficha.Nombre);
        GameObject copia = Object.Instantiate(modelo, raiz.transform);
        copia.name = "Modelo";
        copia.transform.localPosition = Vector3.zero;

        if (copia.GetComponentsInChildren<MeshRenderer>(true).Length == 0)
        {
            Object.DestroyImmediate(raiz);
            informe.Add("AVISO  " + ficha.Nombre + ".fbx no tiene mallas: se usa el provisional");
            return null;
        }

        AjustarMedida(ficha, copia, informe);

        HashSet<string> nombres = new HashSet<string>(
            copia.GetComponentsInChildren<Transform>(true).Select(t => t.name), System.StringComparer.OrdinalIgnoreCase);
        List<string> faltan = ficha.Piezas.Where(p => !nombres.Contains(p)).ToList();
        if (faltan.Count > 0)
            informe.Add("AVISO  " + ficha.Nombre + ": faltan piezas o tienen otro nombre: " + string.Join(", ", faltan));

        if (esHito) PonerColision(raiz);
        return Guardar(raiz, informe);
    }

    // El .fbx que se llama exactamente así, esté en la subcarpeta que esté
    private static string BuscarFbx(string nombre)
    {
        return AssetDatabase.FindAssets(nombre + " t:Model", new[] { CarpetaArte })
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(r => string.Equals(Path.GetFileNameWithoutExtension(r), nombre, System.StringComparison.OrdinalIgnoreCase));
    }

    private static void ImportarFbx(string ruta, Dictionary<string, Material> materiales, bool legible, List<string> informe)
    {
        ModelImporter importador = AssetImporter.GetAtPath(ruta) as ModelImporter;
        if (importador == null) return;

        foreach (Material suyo in AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Material>())
        {
            // Blender añade .001 si ya existía un material con ese nombre
            string nombre = Regex.Replace(suyo.name, @"\.\d+$", "");
            if (materiales.TryGetValue(nombre, out Material nuestro))
                importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), suyo.name), nuestro);
            else
                informe.Add("AVISO  " + Path.GetFileName(ruta) + ": no conozco el material " + suyo.name + ", se queda el suyo");
        }

        importador.globalScale = 1f;
        importador.importCameras = false;
        importador.importLights = false;
        importador.importAnimation = false;
        importador.animationType = ModelImporterAnimationType.None;
        if (legible) importador.isReadable = true;   // el MeshCollider de los hitos lo necesita en el juego compilado
        importador.SaveAndReimport();
    }

    // Solo corrige errores de unidades (centímetros, pulgadas...): una diferencia pequeña se respeta
    private static void AjustarMedida(Ficha ficha, GameObject copia, List<string> informe)
    {
        Vector3 tamano = Limites(copia).size;
        float actual = ficha.Eje == Eje.Ancho ? tamano.x : ficha.Eje == Eje.Alto ? tamano.y : tamano.z;
        if (actual < 0.0001f) return;

        float factor = ficha.Medida / actual;
        if (factor > 0.6f && factor < 1.6f) return;
        copia.transform.localScale *= factor;
        informe.Add("  " + ficha.Nombre + ": medía " + actual.ToString("F2") + " m de " + ficha.Eje.ToString().ToLower() +
                    " y se ajusta a " + ficha.Medida.ToString("F2") + " m. Si se ve raro, revisa la orientación en Blender");
    }

    // ---------- Hitos con el arte que ya hay ----------

    private static void AnadirHito(List<(string, string, GameObject)> hitos, string nombre, string descripcion, string ruta,
                                   float alto, Dictionary<string, Material> materiales, List<string> informe)
    {
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        if (modelo == null)
        {
            informe.Add("AVISO  no encuentro " + ruta + ": este hito no saldrá");
            return;
        }

        GameObject raiz = new GameObject(nombre);
        GameObject copia = Object.Instantiate(modelo, raiz.transform);
        copia.name = "Modelo";
        copia.transform.localPosition = Vector3.zero;

        foreach (Collider colision in copia.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(colision);
        foreach (MeshRenderer render in copia.GetComponentsInChildren<MeshRenderer>(true))
        {
            // Piedra del color del desierto, en vez del gris azulado de Kenney
            render.sharedMaterials = render.sharedMaterials
                .Select(m => materiales[m != null && m.name.Contains("Dark") ? "PS_Roca_Oscura" : "PS_Roca_Clara"]).ToArray();
        }

        copia.transform.localScale *= alto / Mathf.Max(0.001f, Limites(copia).size.y);

        // Apoyado y centrado, un poco hundido porque el suelo no es del todo plano
        Bounds limites = Limites(copia);
        copia.transform.position -= new Vector3(limites.center.x, limites.min.y + 0.25f, limites.center.z);

        PonerColision(raiz);
        hitos.Add((nombre, descripcion, Guardar(raiz, informe)));
    }

    private static void PonerColision(GameObject raiz)
    {
        foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filtro.sharedMesh != null) filtro.gameObject.AddComponent<MeshCollider>().sharedMesh = filtro.sharedMesh;
        }
    }

    private static GameObject Guardar(GameObject raiz, List<string> informe)
    {
        string ruta = CarpetaPrefabs + "/" + raiz.name + ".prefab";
        Vector3 tamano = Limites(raiz).size;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(raiz, ruta);
        Object.DestroyImmediate(raiz);
        informe.Add("OK  " + ruta + "  (" + tamano.x.ToString("F1") + " x " + tamano.y.ToString("F1") + " x " + tamano.z.ToString("F1") + " m)");
        return prefab;
    }

    // ---------- Escena ----------

    private static void ConfigurarEscena(Dictionary<string, GameObject> prefabs,
                                         List<(string nombre, string descripcion, GameObject prefab)> hitos, List<string> informe)
    {
        if (Object.FindFirstObjectByType<TerrenoArena>() == null || Object.FindFirstObjectByType<MotorCoche>() == null)
        {
            informe.Add("AVISO  en la escena abierta no están el terreno y el coche. Abre la escena de conducción y vuelve a ejecutar el menú.");
            return;
        }

        SitiosInteres sitios = Object.FindFirstObjectByType<SitiosInteres>(FindObjectsInactive.Include);
        bool nuevo = sitios == null;
        if (nuevo)
        {
            GameObject objeto = new GameObject("SitiosInteres");
            Undo.RegisterCreatedObjectUndo(objeto, "Configurar sitios de interés");
            sitios = objeto.AddComponent<SitiosInteres>();
        }

        SerializedObject so = new SerializedObject(sitios);
        foreach (Ficha ficha in Fichas)
        {
            if (ficha.Campo != null && prefabs.TryGetValue(ficha.Nombre, out GameObject prefab))
                so.FindProperty(ficha.Campo).objectReferenceValue = prefab;
        }

        // Los hitos se buscan por nombre: los que hayas añadido tú se quedan
        SerializedProperty lista = so.FindProperty("_hitos");
        foreach ((string nombre, string descripcion, GameObject prefab) in hitos)
        {
            SerializedProperty hito = null;
            for (int i = 0; i < lista.arraySize; i++)
            {
                SerializedProperty elemento = lista.GetArrayElementAtIndex(i);
                if (elemento.FindPropertyRelative("Nombre").stringValue == nombre) { hito = elemento; break; }
            }

            if (hito == null)
            {
                lista.arraySize++;
                hito = lista.GetArrayElementAtIndex(lista.arraySize - 1);
                hito.FindPropertyRelative("Nombre").stringValue = nombre;
                hito.FindPropertyRelative("Descripcion").stringValue = descripcion;
                hito.FindPropertyRelative("Prefab").objectReferenceValue = null;   // al crecer, la lista copia el último
            }
            if (prefab != null) hito.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
        }

        // El botín: la caja de siempre y su pieza recogible
        GameObject caja = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCaja);
        Destruible destruible = caja != null ? caja.GetComponentInChildren<Destruible>() : null;
        if (destruible != null)
        {
            so.FindProperty("_caja").objectReferenceValue = caja;
            so.FindProperty("_prefabRecolectable").objectReferenceValue =
                new SerializedObject(destruible).FindProperty("_prefabRecolectable").objectReferenceValue;
        }
        else
        {
            informe.Add("AVISO  no encuentro " + PrefabCaja + ": no habrá cajas ni se soltarán piezas");
        }

        List<MaterialChatarra> piezas = AssetDatabase.FindAssets("t:MaterialChatarra")
            .Select(g => AssetDatabase.LoadAssetAtPath<MaterialChatarra>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null).OrderBy(m => m.name).ToList();
        MaterialChatarra oro = piezas.FirstOrDefault(m => m.name == MaterialOro);
        if (oro == null) informe.Add("AVISO  no encuentro " + MaterialOro + ": los tesoros saldrán sin oro");
        piezas.Remove(oro);

        so.FindProperty("_oro").objectReferenceValue = oro;
        SerializedProperty array = so.FindProperty("_piezas");
        array.arraySize = piezas.Count;
        for (int i = 0; i < piezas.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = piezas[i];

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(sitios);
        EditorSceneManager.MarkSceneDirty(sitios.gameObject.scene);
        informe.Add("ESCENA: " + (nuevo ? "creado" : "actualizado") + " el objeto SitiosInteres, con " + lista.arraySize +
                    " hitos y " + piezas.Count + " materiales. Guarda la escena (Ctrl+S).");
    }

    // ---------- Utilidades ----------

    private static Bounds Limites(GameObject objeto)
    {
        MeshRenderer[] renders = objeto.GetComponentsInChildren<MeshRenderer>(true);
        if (renders.Length == 0) return new Bounds();
        Bounds limites = renders[0].bounds;
        foreach (MeshRenderer render in renders) limites.Encapsulate(render.bounds);
        return limites;
    }

    // Todos los PS_... de la carpeta, más los nuevos que falten
    private static Dictionary<string, Material> CrearMateriales()
    {
        Dictionary<string, Material> materiales = new Dictionary<string, Material>();
        foreach (string guid in AssetDatabase.FindAssets("PS_ t:Material", new[] { CarpetaPS }))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material != null) materiales[material.name] = material;
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (KeyValuePair<string, string> par in Colores)
        {
            if (materiales.ContainsKey(par.Key)) continue;
            ColorUtility.TryParseHtmlString(par.Value, out Color color);
            Material material = new Material(lit);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", par.Key == "PS_Pintura_Averiado" ? 0.4f : 0.08f);
            AssetDatabase.CreateAsset(material, CarpetaPS + "/" + par.Key + ".mat");
            materiales[par.Key] = material;
        }
        return materiales;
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
