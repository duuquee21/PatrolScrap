#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menú: PatrolScrap > Configurar coches abandonados
// 1) Si existe Assets/Arte/cobre.fbx, lo renombra a Pieza_Cobre.fbx y vuelve a configurar las piezas de chatarra.
// 2) Busca en Assets/Arte cualquier .fbx que contenga objetos llamados Coche_* (sirve un fbx suelto por coche
//    o uno solo con todos). Les asigna los materiales PS_... y crea un prefab de cada coche en
//    Assets/Prefabs/Coches, con BoxCollider y Destruible (fragmentos y pieza copiados de Caja_Destruible)
//    y el botín de cada coche (ver TablaBotin).
// 3) Añade los prefabs a la lista "Tipos" de todos los DispersorEntorno de la escena abierta,
//    para que aparezcan repartidos por el mapa.
// Se puede ejecutar varias veces: actualiza en vez de duplicar.
public static class ConfigurarCochesAbandonados
{
    private const string CarpetaArte = "Assets/Arte";
    private const string CarpetaMateriales = "Assets/Materiales";
    private const string CarpetaPS = "Assets/Materiales/Chatarra";
    private const string CarpetaPrefabs = "Assets/Prefabs/Coches";
    private const string PrefabCaja = "Assets/Prefabs/Caja_Destruible.prefab";

    private const float VelocidadMinimaPorDefecto = 9f;     // m/s para romperlos (las cajas, 8)
    private const int Fragmentos = 22;
    private static readonly Color ColorFragmentos = new Color(0.45f, 0.25f, 0.15f);

    // Botín por coche: (asset de MaterialChatarra, mínimo, máximo)
    private static readonly Dictionary<string, (string asset, int min, int max)[]> TablaBotin =
        new Dictionary<string, (string, int, int)[]>
        {
            { "Coche_Sedan",     new[] { ("Material_Metal", 4, 7),  ("Material_Goma", 1, 3), ("Material_Cobre", 0, 2) } },
            { "Coche_Pickup",    new[] { ("Material_Metal", 6, 10), ("Material_Goma", 2, 4), ("Material_Acero", 1, 3), ("Material_Cobre", 1, 2) } },
            { "Coche_Buggy",     new[] { ("Material_Metal", 3, 5),  ("Material_Acero", 2, 4), ("Material_Goma", 2, 4), ("Material_Laton", 0, 2) } },
            { "Coche_Furgoneta", new[] { ("Material_Metal", 5, 8),  ("Material_Goma", 2, 3), ("Material_Aluminio", 1, 3), ("Material_Plastico", 1, 2), ("Material_Cobre", 1, 2) } },
            { "Coche_Camion",    new[] { ("Material_Metal", 8, 14), ("Material_Aluminio", 4, 8), ("Material_Goma", 3, 6), ("Material_Laton", 1, 3), ("Material_Cobre", 2, 4) } },
            { "Coche_Chasis",    new[] { ("Material_Metal", 2, 4),  ("Material_Goma", 0, 2), ("Material_Acero", 0, 2) } },
        };

    // Velocidad (m/s) a la que se rompe cada coche: los grandes aguantan más, el chasis casi nada
    private static readonly Dictionary<string, float> VelocidadRotura = new Dictionary<string, float>
    {
        { "Coche_Sedan", 9f }, { "Coche_Pickup", 10f }, { "Coche_Buggy", 8f },
        { "Coche_Furgoneta", 10f }, { "Coche_Camion", 12f }, { "Coche_Chasis", 7f },
    };

    // Largo real de cada coche en metros (el mismo que sale de Blender)
    private static readonly Dictionary<string, float> Largos = new Dictionary<string, float>
    {
        { "Coche_Sedan", 4.76f }, { "Coche_Pickup", 6.00f }, { "Coche_Buggy", 4.00f },
        { "Coche_Furgoneta", 5.78f }, { "Coche_Camion", 8.44f }, { "Coche_Chasis", 5.08f },
    };

    // Reparto por el mapa: (peso, radio que ocupa en metros). Con peso total 0,07 salen pocos coches frente a las rocas
    // (que suman peso 10): sube o baja los pesos para tener más o menos.
    private static readonly Dictionary<string, (float peso, float radio)> Reparto =
        new Dictionary<string, (float, float)>
        {
            { "Coche_Sedan",     (0.014f, 2.6f) },
            { "Coche_Pickup",    (0.012f, 3.0f) },
            { "Coche_Buggy",     (0.010f, 2.2f) },
            { "Coche_Furgoneta", (0.012f, 3.0f) },
            { "Coche_Camion",    (0.007f, 4.4f) },
            { "Coche_Chasis",    (0.015f, 2.4f) },
        };

    // Materiales que se crean si no existen: color (como en Blender), metálico, brillo
    private static readonly Dictionary<string, (Color color, float metalico, float brillo, float alfa)> Mats =
        new Dictionary<string, (Color, float, float, float)>
        {
            { "PS_Hierro",           (new Color(0.30f, 0.31f, 0.33f), 1.0f, 0.45f, 1f) },
            { "PS_Hierro_Oxidado",   (new Color(0.45f, 0.22f, 0.12f), 0.5f, 0.20f, 1f) },
            { "PS_Acero",            (new Color(0.62f, 0.64f, 0.67f), 1.0f, 0.70f, 1f) },
            { "PS_Aluminio",         (new Color(0.78f, 0.80f, 0.82f), 1.0f, 0.60f, 1f) },
            { "PS_Goma",             (new Color(0.07f, 0.07f, 0.08f), 0.0f, 0.08f, 1f) },
            { "PS_Plastico_Azul",    (new Color(0.18f, 0.38f, 0.62f), 0.0f, 0.45f, 1f) },
            { "PS_Cristal",          (new Color(0.60f, 0.80f, 0.85f), 0.0f, 0.90f, 0.45f) },
            { "PS_Pintura_Roja",     (new Color(0.65f, 0.16f, 0.10f), 0.2f, 0.40f, 1f) },
            { "PS_Pintura_Amarilla", (new Color(0.85f, 0.65f, 0.12f), 0.2f, 0.40f, 1f) },
            { "PS_Pintura_Blanca",   (new Color(0.82f, 0.80f, 0.74f), 0.2f, 0.35f, 1f) },
            { "PS_Quemado",          (new Color(0.08f, 0.07f, 0.07f), 0.3f, 0.10f, 1f) },
            { "PS_Hueso",            (new Color(0.88f, 0.84f, 0.74f), 0.0f, 0.15f, 1f) },
            { "PS_Cuero",            (new Color(0.33f, 0.20f, 0.13f), 0.0f, 0.30f, 1f) },
            { "PS_Tela",             (new Color(0.62f, 0.55f, 0.42f), 0.0f, 0.05f, 1f) },
            { "PS_Ventana",          (new Color(0.10f, 0.14f, 0.16f), 0.0f, 0.85f, 1f) },
        };

    [MenuItem("PatrolScrap/Configurar coches abandonados")]
    public static void Configurar()
    {
        AsegurarCarpeta(CarpetaPS);
        AsegurarCarpeta(CarpetaPrefabs);
        var informe = new List<string>();

        // 1) El fbx del cobre: lo dejamos con el nombre que espera el configurador de piezas
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CarpetaArte + "/cobre.fbx") != null &&
            AssetDatabase.LoadAssetAtPath<GameObject>(CarpetaArte + "/Pieza_Cobre.fbx") == null)
        {
            string error = AssetDatabase.MoveAsset(CarpetaArte + "/cobre.fbx", CarpetaArte + "/Pieza_Cobre.fbx");
            informe.Add(string.IsNullOrEmpty(error) ? "cobre.fbx renombrado a Pieza_Cobre.fbx" : "AVISO renombrando cobre.fbx: " + error);
            AssetDatabase.Refresh();
        }
        // Siempre: vuelve a configurar las piezas (materiales, y sin camara ni luz dentro de los fbx)
        ConfigurarPiezasChatarra.Configurar();

        // Referencias que copiamos de la caja destruible que ya tienes
        GameObject caja = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCaja);
        Destruible cajaDestruible = caja != null ? caja.GetComponentInChildren<Destruible>() : null;
        Object prefabFragmento = null, prefabRecolectable = null;
        int capa = 0;
        if (cajaDestruible != null)
        {
            var origen = new SerializedObject(cajaDestruible);
            prefabFragmento = origen.FindProperty("_prefabFragmento").objectReferenceValue;
            prefabRecolectable = origen.FindProperty("_prefabRecolectable").objectReferenceValue;
            capa = cajaDestruible.gameObject.layer;
        }
        else
        {
            informe.Add("AVISO: no encuentro " + PrefabCaja + ": los coches saldrán sin fragmentos ni pieza recolectable");
        }

        Dictionary<string, Material> materiales = CrearMateriales();

        // 2) Buscar los coches en los fbx de Assets/Arte
        var coches = new List<(string nombre, GameObject nodo)>();
        var vistos = new HashSet<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { CarpetaArte }))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (modelo == null) continue;

            var nodos = modelo.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("Coche_")).ToList();
            if (nodos.Count == 0) continue;

            AsignarMateriales(ruta, materiales);                          // reimporta el fbx
            modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            foreach (Transform t in modelo.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Coche_")) continue;
                string nombre = Regex.Match(t.name, "^Coche_[A-Za-z0-9]+").Value;
                if (nombre.Length == 0 || !vistos.Add(nombre)) continue;
                coches.Add((nombre, t.gameObject));
            }
        }

        if (coches.Count == 0)
        {
            Debug.LogWarning("No encuentro ningún objeto Coche_* en los .fbx de " + CarpetaArte);
            Debug.Log(string.Join("\n", informe));
            return;
        }

        var prefabs = new Dictionary<string, GameObject>();
        foreach (var coche in coches.OrderBy(c => c.nombre))
        {
            // Raíz limpia, sin giro ni escala: el DispersorEntorno solo le pone su propio giro al colocarla.
            // El modelo va dentro con el giro (-90 en X) y la escala que trae el .fbx de Blender.
            GameObject instancia = new GameObject(coche.nombre);
            instancia.layer = capa;
            GameObject modelo3D = (GameObject)Object.Instantiate(coche.nodo, instancia.transform);
            modelo3D.name = "Modelo";
            modelo3D.transform.localPosition = Vector3.zero;   // en el fbx conjunto están en fila: los traemos al origen

            // Tamaño real: forzamos el largo del coche (mide lo mismo que en Blender, sea cual sea la escala del fbx)
            if (Largos.TryGetValue(coche.nombre, out float esperado))
            {
                Bounds mundo = LimitesMundo(modelo3D);
                float actual = Mathf.Max(mundo.size.x, mundo.size.z);
                if (actual > 0.01f && Mathf.Abs(actual / esperado - 1f) > 0.02f)
                {
                    informe.Add("  " + coche.nombre + ": el modelo medía " + actual.ToString("F2") + " m y se ajusta a " + esperado.ToString("F2") + " m");
                    modelo3D.transform.localScale *= esperado / actual;
                }
            }

            // Collider: una caja que envuelve todo el coche
            Bounds limites = CalcularLimitesLocales(instancia);
            var colision = instancia.AddComponent<BoxCollider>();
            colision.center = limites.center;
            colision.size = limites.size;

            // Destruible
            var destruible = instancia.AddComponent<Destruible>();
            var so = new SerializedObject(destruible);
            so.FindProperty("_velocidadMinima").floatValue =
                VelocidadRotura.TryGetValue(coche.nombre, out float velocidadRotura) ? velocidadRotura : VelocidadMinimaPorDefecto;
            SerializedProperty diagnostico = so.FindProperty("_mostrarDiagnostico");
            if (diagnostico != null) diagnostico.boolValue = true;   // escribe en consola cada golpe; desmárcalo cuando lo tengas ajustado
            so.FindProperty("_cantidadFragmentos").intValue = Fragmentos;
            so.FindProperty("_colorFragmentos").colorValue = ColorFragmentos;
            so.FindProperty("_fuerzaFragmentos").floatValue = 9f;
            so.FindProperty("_prefabFragmento").objectReferenceValue = prefabFragmento;
            so.FindProperty("_prefabRecolectable").objectReferenceValue = prefabRecolectable;

            (string asset, int min, int max)[] botin = TablaBotin.ContainsKey(coche.nombre)
                ? TablaBotin[coche.nombre] : new[] { ("Material_Metal", 3, 6) };
            var lista = new List<(MaterialChatarra tipo, int min, int max)>();
            foreach (var b in botin)
            {
                var tipo = AssetDatabase.LoadAssetAtPath<MaterialChatarra>(CarpetaMateriales + "/" + b.asset + ".asset");
                if (tipo == null) { informe.Add("  (" + coche.nombre + ": no existe " + b.asset + ", se omite del botín)"); continue; }
                lista.Add((tipo, b.min, b.max));
            }
            SerializedProperty array = so.FindProperty("_botin");
            array.arraySize = lista.Count;
            for (int i = 0; i < lista.Count; i++)
            {
                SerializedProperty el = array.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Tipo").objectReferenceValue = lista[i].tipo;
                el.FindPropertyRelative("Minimo").intValue = lista[i].min;
                el.FindPropertyRelative("Maximo").intValue = lista[i].max;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            string rutaPrefab = CarpetaPrefabs + "/" + coche.nombre + ".prefab";
            GameObject guardado = PrefabUtility.SaveAsPrefabAsset(instancia, rutaPrefab);
            Object.DestroyImmediate(instancia);
            prefabs[coche.nombre] = guardado;
            informe.Add("OK  " + rutaPrefab + "  (botín: " + lista.Count + " tipos, caja " + limites.size.ToString("F1") + ")");
        }

        // 3) Repartirlos por el mapa
        informe.AddRange(AnadirAlDispersor(prefabs));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Coches abandonados configurados:\n" + string.Join("\n", informe));
    }

    private static List<string> AnadirAlDispersor(Dictionary<string, GameObject> prefabs)
    {
        var informe = new List<string>();
        DispersorEntorno[] dispersores = Object.FindObjectsByType<DispersorEntorno>(FindObjectsSortMode.None);
        if (dispersores.Length == 0)
        {
            informe.Add("AVISO: no hay ningún DispersorEntorno en la escena abierta. Abre la escena de conducción y vuelve a ejecutar el menú.");
            return informe;
        }

        foreach (DispersorEntorno dispersor in dispersores)
        {
            var so = new SerializedObject(dispersor);
            SerializedProperty tipos = so.FindProperty("_tipos");

            foreach (var par in prefabs)
            {
                (float peso, float radio) datos = Reparto.ContainsKey(par.Key) ? Reparto[par.Key] : (0.01f, 3f);

                // ¿Ya existe un tipo con este nombre? Entonces se actualiza
                SerializedProperty tipo = null;
                for (int i = 0; i < tipos.arraySize; i++)
                {
                    SerializedProperty el = tipos.GetArrayElementAtIndex(i);
                    if (el.FindPropertyRelative("_nombre").stringValue == par.Key) { tipo = el; break; }
                }
                if (tipo == null)
                {
                    tipos.InsertArrayElementAtIndex(tipos.arraySize);
                    tipo = tipos.GetArrayElementAtIndex(tipos.arraySize - 1);
                }

                tipo.FindPropertyRelative("_nombre").stringValue = par.Key;
                tipo.FindPropertyRelative("_prefab").objectReferenceValue = par.Value;
                tipo.FindPropertyRelative("_peso").floatValue = datos.peso;
                tipo.FindPropertyRelative("_escalaMinima").floatValue = 0.95f;
                tipo.FindPropertyRelative("_escalaMaxima").floatValue = 1.1f;
                tipo.FindPropertyRelative("_radio").floatValue = datos.radio;
                tipo.FindPropertyRelative("_hundir").floatValue = 0.04f;
                tipo.FindPropertyRelative("_alinearConSuelo").floatValue = 0.5f;
                tipo.FindPropertyRelative("_conColision").boolValue = true;
                tipo.FindPropertyRelative("_densidadFueraDeGrupos").floatValue = 0.03f;
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(dispersor);
            EditorSceneManager.MarkSceneDirty(dispersor.gameObject.scene);
            informe.Add("DISPERSOR '" + dispersor.name + "': " + prefabs.Count + " coches añadidos a Tipos. Guarda la escena (Ctrl+S).");
        }
        return informe;
    }

    private static Bounds LimitesMundo(GameObject objeto)
    {
        Renderer[] renders = objeto.GetComponentsInChildren<Renderer>();
        Bounds b = renders[0].bounds;
        foreach (Renderer r in renders) b.Encapsulate(r.bounds);
        return b;
    }

    // Caja que envuelve todas las mallas, en el espacio local de la raíz (vale aunque el modelo venga girado)
    private static Bounds CalcularLimitesLocales(GameObject raiz)
    {
        bool primero = true;
        Bounds resultado = new Bounds();
        foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>())
        {
            if (filtro.sharedMesh == null) continue;
            Bounds m = filtro.sharedMesh.bounds;
            Matrix4x4 aLocal = raiz.transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = m.center + Vector3.Scale(m.extents, new Vector3(
                    (i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 punto = aLocal.MultiplyPoint3x4(esquina);
                if (primero) { resultado = new Bounds(punto, Vector3.zero); primero = false; }
                else resultado.Encapsulate(punto);
            }
        }
        return resultado;
    }

    private static Dictionary<string, Material> CrearMateriales()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        var resultado = new Dictionary<string, Material>();
        foreach (var par in Mats)
        {
            string ruta = CarpetaPS + "/" + par.Key + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, ruta);
                Color c = par.Value.color.gamma; c.a = par.Value.alfa;
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Metallic", par.Value.metalico);
                mat.SetFloat("_Smoothness", par.Value.brillo);
                if (par.Value.alfa < 1f) PonerTransparente(mat);
                EditorUtility.SetDirty(mat);
            }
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

    private static void AsegurarCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        AsegurarCarpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }
}
#endif
