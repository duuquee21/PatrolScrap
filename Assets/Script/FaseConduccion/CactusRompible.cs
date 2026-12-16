using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Se ajustan en el Inspector de Entorno (DispersorEntorno), que es quien crea los cactus
[Serializable]
public class AjustesRotura
{
    [Range(2, 30)] public int Trozos = 14;
    public float Fuerza = 4.5f;                            // m/s con los que salen despedidos en un golpe fuerte
    [Range(0f, 1.5f)] public float Arrastre = 0.6f;        // parte de la velocidad del coche que se llevan los trozos
    [Range(0.5f, 2f)] public float EscalaTrozos = 1.15f;   // algo más grandes que los reales, para que se vean desde la cámara
    public float Vida = 3.5f;                              // s antes de encogerse y desaparecer
    [Range(0f, 0.5f)] public float FrenoCoche = 0.03f;     // parte de la velocidad que pierde el coche en cada cactus
}

// Un cactus que revienta en pedazos cuando lo toca el coche. Los pedazos son cortes de su propia malla.
// Usa un trigger y no un choque sólido: así el coche lo atraviesa sin quedarse clavado.
// El modelo necesita "Read/Write" activado en su importación
public class CactusRompible : MonoBehaviour
{
    private class TrozoListo
    {
        public Mesh Malla;
        public Vector3 Centro;   // en el espacio de la malla original
    }

    private const float AlturaMinima = 1.5f;        // m: la zona llega al menos hasta la carrocería
    private const float VelocidadFuerte = 18f;      // m/s a los que el golpe es máximo

    // Cada malla se corta una sola vez y todos los cactus iguales comparten los trozos
    private static readonly Dictionary<Mesh, List<TrozoListo>> Cortes = new Dictionary<Mesh, List<TrozoListo>>();
    private static readonly Dictionary<Material, Material> Pulpas = new Dictionary<Material, Material>();

    // Avisa al romperse cualquiera, con su posición (lo usan los mapas del tesoro)
    public static event Action<Vector3> AlRomperse;

    private AjustesRotura _ajustes;
    private bool _roto;

    // Con la recarga de dominio desactivada, lo estático sobrevive entre partidas pero las mallas no
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Cortes.Clear();
        Pulpas.Clear();
    }

    public void Configurar(AjustesRotura ajustes)
    {
        _ajustes = ajustes;
        CrearZona();

        // Se corta ya, al cargar, para que el primer golpe no dé un tirón
        foreach (MeshFilter filtro in GetComponentsInChildren<MeshFilter>()) ObtenerTrozos(filtro.sharedMesh, ajustes.Trozos);
    }

    private void OnTriggerEnter(Collider otro)
    {
        if (_roto) return;

        Rigidbody coche = otro.attachedRigidbody;
        if (coche == null || !coche.TryGetComponent(out MotorCoche _)) return;

        _roto = true;   // el coche puede tener varios colliders
        Romper(coche);
    }

    private void Romper(Rigidbody coche)
    {
        Vector3 velocidad = coche.linearVelocity;
        velocidad.y = 0f;
        float golpe = Mathf.Clamp01(velocidad.magnitude / VelocidadFuerte);

        // El empujón sale desde abajo, del lado por el que llega el coche
        Vector3 origen = transform.position - velocidad.normalized * 0.4f;
        foreach (MeshFilter filtro in GetComponentsInChildren<MeshFilter>()) LanzarTrozos(filtro, origen, velocidad, golpe);

        coche.linearVelocity -= velocidad * _ajustes.FrenoCoche;
        if (coche.TryGetComponent(out VibracionMando vibracion)) vibracion.Golpe(golpe * 0.6f);
        AlRomperse?.Invoke(transform.position);

        Destroy(gameObject);
    }

    private void LanzarTrozos(MeshFilter filtro, Vector3 origen, Vector3 velocidadCoche, float golpe)
    {
        if (!filtro.TryGetComponent(out MeshRenderer original)) return;

        Transform modelo = filtro.transform;
        Material piel = original.sharedMaterial;
        Material[] materiales = { piel, PulpaDe(piel) };
        float fuerza = _ajustes.Fuerza * Mathf.Lerp(0.35f, 1f, golpe);
        int capa = LayerMask.NameToLayer("Fragmentos");   // solo choca con el suelo

        foreach (TrozoListo trozo in ObtenerTrozos(filtro.sharedMesh, _ajustes.Trozos))
        {
            GameObject objeto = new GameObject("TrozoCactus");
            if (capa >= 0) objeto.layer = capa;

            Vector3 posicion = modelo.TransformPoint(trozo.Centro);
            objeto.transform.SetPositionAndRotation(posicion, modelo.rotation);
            objeto.transform.localScale = modelo.lossyScale * _ajustes.EscalaTrozos;

            objeto.AddComponent<MeshFilter>().sharedMesh = trozo.Malla;
            MeshRenderer render = objeto.AddComponent<MeshRenderer>();
            render.sharedMaterials = materiales;
            render.shadowCastingMode = original.shadowCastingMode;

            objeto.AddComponent<BoxCollider>();   // se ajusta solo a la malla
            Rigidbody cuerpo = objeto.AddComponent<Rigidbody>();
            cuerpo.mass = 0.5f;
            cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
            cuerpo.maxAngularVelocity = 25f;
            cuerpo.maxDepenetrationVelocity = 3f;   // los que nacen tocando la arena no salen disparados

            cuerpo.linearVelocity = velocidadCoche * (_ajustes.Arrastre * Random.Range(0.6f, 1.3f))
                                  + (posicion - origen).normalized * (fuerza * Random.Range(0.6f, 1.2f))
                                  + Vector3.up * (fuerza * Random.Range(0.4f, 1.1f));
            cuerpo.angularVelocity = Random.insideUnitSphere * Mathf.Lerp(6f, 20f, golpe);

            objeto.AddComponent<TrozoTemporal>().Vida = _ajustes.Vida * Random.Range(0.8f, 1.2f);
        }
    }

    // Caja que envuelve el modelo, estirada hacia arriba si es más bajo que la carrocería
    private void CrearZona()
    {
        Bounds limites = default;
        bool hay = false;

        foreach (MeshFilter filtro in GetComponentsInChildren<MeshFilter>())
        {
            if (filtro.sharedMesh == null) continue;
            Matrix4x4 aLocal = transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
            Bounds malla = filtro.sharedMesh.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 signo = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                Vector3 esquina = aLocal.MultiplyPoint3x4(malla.center + Vector3.Scale(malla.extents, signo));
                if (hay) limites.Encapsulate(esquina);
                else { limites = new Bounds(esquina, Vector3.zero); hay = true; }
            }
        }
        if (!hay) return;

        float alto = AlturaMinima / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        if (limites.size.y < alto) limites.max = new Vector3(limites.max.x, limites.min.y + alto, limites.max.z);

        BoxCollider zona = gameObject.AddComponent<BoxCollider>();
        zona.isTrigger = true;
        zona.center = limites.center;
        zona.size = limites.size;
    }

    // ---------- Trozos ----------

    private static List<TrozoListo> ObtenerTrozos(Mesh malla, int cantidad)
    {
        if (malla != null && Cortes.TryGetValue(malla, out List<TrozoListo> listos)) return listos;

        listos = new List<TrozoListo>();
        if (malla == null) return listos;
        Cortes[malla] = listos;

        if (!malla.isReadable)
        {
            Debug.LogWarning("CactusRompible: activa Read/Write en la importación de " + malla.name + " para que se rompa en trozos.");
            return listos;
        }

        CortadorMalla.Trozo entero = new CortadorMalla.Trozo();
        Vector3[] posiciones = malla.vertices;
        Vector3[] normales = malla.normals;
        Vector2[] uvs = malla.uv;
        foreach (int i in malla.triangles)
        {
            entero.Piel.Add(new CortadorMalla.Vertice
            {
                Pos = posiciones[i],
                Normal = normales.Length > i ? normales[i] : Vector3.up,
                Uv = uvs.Length > i ? uvs[i] : Vector2.zero
            });
        }
        if (entero.Vacio) return listos;

        foreach (CortadorMalla.Trozo trozo in CortadorMalla.Cortar(entero, cantidad, new System.Random(malla.vertexCount)))
        {
            listos.Add(CrearMalla(trozo));
        }
        return listos;
    }

    // Submalla 0 = piel, submalla 1 = pulpa. Centrada en el origen, para que el trozo gire sobre sí mismo
    private static TrozoListo CrearMalla(CortadorMalla.Trozo trozo)
    {
        Vector3 centro = trozo.Limites().center;
        int total = trozo.Piel.Count + trozo.Interior.Count;
        List<Vector3> posiciones = new List<Vector3>(total);
        List<Vector3> normales = new List<Vector3>(total);
        List<Vector2> uvs = new List<Vector2>(total);
        List<int> piel = new List<int>(trozo.Piel.Count);
        List<int> pulpa = new List<int>(trozo.Interior.Count);

        void Anadir(List<CortadorMalla.Vertice> origen, List<int> indices)
        {
            foreach (CortadorMalla.Vertice v in origen)
            {
                indices.Add(posiciones.Count);
                posiciones.Add(v.Pos - centro);
                normales.Add(v.Normal);
                uvs.Add(v.Uv);
            }
        }
        Anadir(trozo.Piel, piel);
        Anadir(trozo.Interior, pulpa);

        Mesh malla = new Mesh { name = "TrozoCactus", subMeshCount = 2 };
        malla.SetVertices(posiciones);
        malla.SetNormals(normales);
        malla.SetUVs(0, uvs);
        malla.subMeshCount = 2;
        malla.SetTriangles(piel, 0);
        malla.SetTriangles(pulpa, 1);
        malla.RecalculateBounds();
        return new TrozoListo { Malla = malla, Centro = centro };
    }

    // El interior: el mismo material, mucho más claro
    private static Material PulpaDe(Material piel)
    {
        if (piel == null) return null;
        if (Pulpas.TryGetValue(piel, out Material pulpa)) return pulpa;

        pulpa = new Material(piel) { name = piel.name + "_Pulpa", mainTexture = null };
        pulpa.color = Color.Lerp(piel.color, new Color(0.95f, 1f, 0.80f), 0.6f);
        Pulpas[piel] = pulpa;
        return pulpa;
    }
}

// Pasado su tiempo, el trozo se encoge y desaparece
public class TrozoTemporal : MonoBehaviour
{
    private const float DuracionEncoger = 0.4f;

    public float Vida;

    private Vector3 _escala;
    private float _edad;

    private void Start()
    {
        _escala = transform.localScale;
    }

    private void Update()
    {
        _edad += Time.deltaTime;
        if (_edad < Vida) return;

        float t = (_edad - Vida) / DuracionEncoger;
        if (t >= 1f) Destroy(gameObject);
        else transform.localScale = _escala * (1f - t);
    }
}
