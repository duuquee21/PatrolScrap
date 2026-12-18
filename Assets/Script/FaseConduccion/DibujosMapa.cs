using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Dibujos a tinta para el mapa grande, como los de los mapas de papel.
// No se dibujan a mano: se fotografía el modelo 3D de verdad, solo y lejos de todo, y la foto se pasa a trazos
// (contorno grueso, aristas finas y rayado en las zonas oscuras). Si cambias un modelo, su dibujo cambia solo.
public static class DibujosMapa
{
    public enum Vista
    {
        TresCuartos,   // edificios e hitos: desde delante, a un lado y algo por encima
        Perfil,        // animales de pie: de lado
        Vuelo          // pájaros: desde arriba, con las alas abiertas
    }

    public static readonly Color Tinta = new Color(0.25f, 0.17f, 0.11f);
    public static readonly Color Papel = new Color(0.92f, 0.84f, 0.67f);

    private const int Capa = 31;          // capa sin usar: la cámara del dibujo solo ve el modelo
    private const int Lado = 256;         // px del dibujo
    private const int Escala = 2;         // se calcula al doble y se reduce: trazos sin dientes
    private static readonly Vector3 Lejos = new Vector3(0f, -5000f, 0f);

    // null si el modelo no tiene nada que dibujar
    public static Sprite Dibujar(GameObject modelo, Vista vista)
    {
        if (modelo == null) return null;

        GameObject copia = CopiaVisual(modelo);
        if (copia == null) return null;

        Color32[] foto;
        try
        {
            foto = Fotografiar(copia, vista, Lado * Escala);
        }
        finally
        {
            Object.DestroyImmediate(copia);   // ya: que no lo vea ninguna otra cámara
        }
        return foto != null ? ATinta(foto, Lado * Escala) : null;
    }

    // ---------- Foto ----------

    // Solo las mallas visibles, sin scripts ni colisiones: sirve igual para un prefab, un objeto de la escena
    // o un modelo provisional
    private static GameObject CopiaVisual(GameObject modelo)
    {
        GameObject raiz = new GameObject("DibujoMapa") { layer = Capa };
        raiz.transform.position = Lejos;
        Matrix4x4 aLocal = modelo.transform.worldToLocalMatrix;
        int piezas = 0;

        foreach (MeshRenderer render in modelo.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filtro = render.GetComponent<MeshFilter>();
            if (!render.enabled || filtro == null || filtro.sharedMesh == null || !Activo(render.transform, modelo.transform)) continue;

            Matrix4x4 m = aLocal * render.transform.localToWorldMatrix;
            GameObject pieza = new GameObject(render.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = Capa };
            pieza.transform.SetParent(raiz.transform, false);
            pieza.transform.localPosition = m.GetPosition();
            pieza.transform.localRotation = m.rotation;
            pieza.transform.localScale = m.lossyScale;
            pieza.GetComponent<MeshFilter>().sharedMesh = filtro.sharedMesh;

            MeshRenderer nuevo = pieza.GetComponent<MeshRenderer>();
            nuevo.sharedMaterials = render.sharedMaterials;
            nuevo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piezas++;
        }

        if (piezas > 0) return raiz;
        Object.DestroyImmediate(raiz);
        return null;
    }

    // En un prefab sin instanciar no vale activeInHierarchy: se miran los padres uno a uno
    private static bool Activo(Transform pieza, Transform raiz)
    {
        for (Transform t = pieza; t != null && t != raiz.parent; t = t.parent)
        {
            if (!t.gameObject.activeSelf) return false;
        }
        return true;
    }

    private static Color32[] Fotografiar(GameObject copia, Vista vista, int n)
    {
        Quaternion giro = vista == Vista.Perfil ? Quaternion.Euler(8f, -90f, 0f)
                        : vista == Vista.Vuelo ? Quaternion.Euler(72f, 20f, 0f)
                        : Quaternion.Euler(42f, 35f, 0f);
        Quaternion inversa = Quaternion.Inverse(giro);

        // Encuadre: lo que ocupa el modelo visto desde la cámara
        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        foreach (Renderer render in copia.GetComponentsInChildren<Renderer>())
        {
            Bounds b = render.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 visto = inversa * esquina;
                min = Vector3.Min(min, visto);
                max = Vector3.Max(max, visto);
            }
        }
        Vector3 tamano = max - min;
        if (tamano.x <= 0f || tamano.y <= 0f) return null;

        GameObject objeto = new GameObject("CamaraDibujo");
        Camera camara = objeto.AddComponent<Camera>();
        camara.enabled = false;
        camara.orthographic = true;
        camara.orthographicSize = Mathf.Max(tamano.x, tamano.y) * 0.5f * 1.08f;
        camara.aspect = 1f;
        camara.nearClipPlane = 0.1f;
        camara.farClipPlane = tamano.z + 20f;
        camara.cullingMask = 1 << Capa;
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = new Color(0f, 0f, 0f, 0f);
        camara.allowHDR = false;
        camara.allowMSAA = false;
        objeto.transform.SetPositionAndRotation(giro * new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, min.z - 10f), giro);

        UniversalAdditionalCameraData datos = camara.GetUniversalAdditionalCameraData();
        if (datos != null)
        {
            datos.renderShadows = false;
            datos.renderPostProcessing = false;
            datos.antialiasing = AntialiasingMode.None;
        }

        RenderTexture destino = RenderTexture.GetTemporary(n, n, 24, RenderTextureFormat.ARGB32);
        camara.targetTexture = destino;
        bool niebla = RenderSettings.fog;
        RenderSettings.fog = false;
        camara.Render();
        RenderSettings.fog = niebla;

        RenderTexture anterior = RenderTexture.active;
        RenderTexture.active = destino;
        Texture2D lectura = new Texture2D(n, n, TextureFormat.RGBA32, false);
        lectura.ReadPixels(new Rect(0, 0, n, n), 0, 0);
        RenderTexture.active = anterior;

        Color32[] pixeles = lectura.GetPixels32();
        Object.Destroy(lectura);
        camara.targetTexture = null;
        RenderTexture.ReleaseTemporary(destino);
        Object.DestroyImmediate(objeto);
        return pixeles;
    }

    // ---------- De foto a tinta ----------

    private static Sprite ATinta(Color32[] foto, int n)
    {
        float[] alfa = new float[n * n];
        float[] luz = new float[n * n];
        int dentro = 0;
        for (int i = 0; i < foto.Length; i++)
        {
            alfa[i] = foto[i].a / 255f;
            luz[i] = (0.30f * foto[i].r + 0.59f * foto[i].g + 0.11f * foto[i].b) / 255f;
            if (alfa[i] > 0.5f) dentro++;
        }
        if (dentro == 0) return null;

        // La luz se mide contra la del propio modelo: así un objeto claro también tiene sombras rayadas
        float[] luces = new float[dentro];
        for (int i = 0, k = 0; i < foto.Length; i++)
        {
            if (alfa[i] > 0.5f) luces[k++] = luz[i];
        }
        Array.Sort(luces);
        float oscuro = luces[(int)(dentro * 0.08f)];
        float claro = luces[(int)(dentro * 0.92f)];
        float rango = Mathf.Max(0.05f, claro - oscuro);

        bool Dentro(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && alfa[y * n + x] > 0.5f;
        float Luz(int x, int y) => (luz[Mathf.Clamp(y, 0, n - 1) * n + Mathf.Clamp(x, 0, n - 1)] - oscuro) / rango;

        float[] tinta = new float[n * n];
        bool[] relleno = new bool[n * n];
        int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                // Pulso de dibujante: el papel se lee un poco ondulado
                int sx = x + Mathf.RoundToInt(1.8f * Mathf.Sin(y * 0.035f + 0.7f) + 0.9f * Mathf.Sin(y * 0.11f));
                int sy = y + Mathf.RoundToInt(1.8f * Mathf.Sin(x * 0.031f + 2.1f) + 0.9f * Mathf.Sin(x * 0.13f + 1f));
                if (!Dentro(sx, sy)) continue;

                int i = y * n + x;
                relleno[i] = true;
                float t = 0f;

                // Contorno: algo de fuera a menos de 6 px
                for (int d = 0; d < 8 && t < 1f; d++)
                {
                    if (!Dentro(sx + dx[d] * 3, sy + dy[d] * 3) || !Dentro(sx + dx[d] * 6, sy + dy[d] * 6)) t = 1f;
                }

                // Aristas: donde la luz cambia de golpe (las caras del low-poly)
                float l = Luz(sx, sy);
                float salto = Mathf.Max(Mathf.Abs(l - Luz(sx + 3, sy)), Mathf.Abs(l - Luz(sx, sy + 3)));
                if (salto > 0.18f) t = Mathf.Max(t, 0.8f);

                // Rayado en lo oscuro, y cruzado en lo muy oscuro
                if (l < 0.5f && Mod(sx - sy, 12) < 2.6f) t = Mathf.Max(t, 0.6f);
                if (l < 0.2f && Mod(sx + sy, 12) < 2.6f) t = Mathf.Max(t, 0.6f);

                tinta[i] = t;
            }
        });

        // Se reduce a la mitad: cada píxel final es la media de cuatro
        Color32[] salida = new Color32[Lado * Lado];
        for (int y = 0; y < Lado; y++)
        {
            for (int x = 0; x < Lado; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int k = 0; k < Escala * Escala; k++)
                {
                    int i = (y * Escala + k / Escala) * n + x * Escala + k % Escala;
                    if (!relleno[i]) continue;
                    Color c = Color.Lerp(Papel, Tinta, tinta[i]);
                    r += c.r; g += c.g; b += c.b; a += 1f;
                }
                if (a <= 0f) continue;
                salida[y * Lado + x] = new Color(r / a, g / a, b / a, a / (Escala * Escala));
            }
        }

        Texture2D textura = new Texture2D(Lado, Lado, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            hideFlags = HideFlags.DontSave
        };
        textura.SetPixels32(salida);
        textura.Apply(true, true);
        return Sprite.Create(textura, new Rect(0, 0, Lado, Lado), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float Mod(int v, int m)
    {
        int r = v % m;
        return r < 0 ? r + m : r;
    }
}
