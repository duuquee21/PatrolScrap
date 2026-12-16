using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Un tipo de decoración: solo datos. Si no tiene prefab, el dispersor crea una roca de formas irregulares
[Serializable]
public class TipoDecoracion
{
    [SerializeField] private string _nombre = "Roca";
    [SerializeField] private GameObject _prefab;                                  // vacío = roca generada por código
    [SerializeField] private Color _color = new Color(0.58f, 0.45f, 0.35f);       // solo para las rocas generadas
    [SerializeField, Min(0.01f)] private float _peso = 1f;                        // más peso = sale más a menudo
    [SerializeField, Min(0.05f)] private float _escalaMinima = 0.8f;
    [SerializeField, Min(0.05f)] private float _escalaMaxima = 1.6f;
    [SerializeField, Min(0.1f)] private float _radio = 1f;                        // espacio que ocupa a escala 1 (m): evita que se solapen
    [SerializeField] private float _hundir = 0.2f;                                // m metidos en la arena, para que no floten
    [SerializeField, Range(0f, 1f)] private float _alinearConSuelo = 0.4f;        // 0 = siempre vertical, 1 = sigue la pendiente
    [SerializeField] private bool _conColision = true;                            // las piedras pequeñas mejor sin colisión
    [SerializeField, Range(0f, 1f)] private float _densidadFueraDeGrupos = 0.05f; // probabilidad de salir fuera de las zonas con cosas

    public string Nombre => _nombre;
    public GameObject Prefab => _prefab;
    public Color Color => _color;
    public float Peso => _peso;
    public float EscalaMinima => _escalaMinima;
    public float EscalaMaxima => Mathf.Max(_escalaMinima, _escalaMaxima);
    public float Radio => _radio;
    public float Hundir => _hundir;
    public float AlinearConSuelo => _alinearConSuelo;
    public bool ConColision => _conColision;
    public float DensidadFueraDeGrupos => _densidadFueraDeGrupos;

    public TipoDecoracion() { }

    public TipoDecoracion(string nombre, Color color, float peso, float escalaMin, float escalaMax,
                          float radio, float hundir, float alinear, bool colision, float densidadFuera)
    {
        _nombre = nombre;
        _color = color;
        _peso = peso;
        _escalaMinima = escalaMin;
        _escalaMaxima = escalaMax;
        _radio = radio;
        _hundir = hundir;
        _alinearConSuelo = alinear;
        _conColision = colision;
        _densidadFueraDeGrupos = densidadFuera;
    }
}

// Reparte decoración por el desierto al empezar la partida.
// Dos trucos para que no parezca "papel pintado":
//  1) Va en grupos: un ruido decide dónde hay zonas con cosas y dónde hay arena limpia.
//  2) Respeta la zona de la base y una distancia mínima entre objetos.
public class DispersorEntorno : MonoBehaviour
{
    [Header("Dónde")]
    [SerializeField] private Collider _terreno;                      // si se deja vacío, busca el TerrenoArena
    [SerializeField] private LayerMask _capaSuelo;                   // si se deja vacío, usa la capa "Suelo"
    [SerializeField] private float _margenBorde = 8f;                // m sin decoración junto al borde del terreno
    [SerializeField] private Vector2 _centroZonaLibre = Vector2.zero;   // X y Z de la base
    [SerializeField] private float _radioZonaLibre = 45f;            // m sin decoración alrededor de la base

    [Header("Cuánto")]
    [SerializeField] private int _intentos = 4000;                   // veces que probamos a colocar algo
    [SerializeField] private int _maximoObjetos = 900;               // tope de objetos en total
    [SerializeField] private int _semilla = 42;                      // cambia el número, cambia el reparto

    [Header("Grupos")]
    [SerializeField] private float _escalaGrupos = 0.015f;           // más alto = grupos más pequeños y más numerosos
    [SerializeField, Range(0f, 1f)] private float _umbralGrupo = 0.55f;   // más alto = menos zonas con cosas
    [SerializeField, Range(0.01f, 0.4f)] private float _suavidadGrupo = 0.12f;   // lo gradual que es el borde de cada grupo

    [Header("Colocación")]
    [SerializeField] private float _separacionExtra = 0.5f;          // m de aire entre objetos, además de su tamaño
    [SerializeField, Range(5f, 80f)] private float _pendienteMaxima = 40f;   // grados: no se colocan en pendientes más fuertes
    [SerializeField] private bool _proyectarSombras = false;         // más bonito, más caro

    [Header("Rocas generadas")]
    [SerializeField] private Material _materialRocas;                // opcional: si se deja vacío se crea uno con el color de cada tipo

    [Header("Se rompen al chocar")]
    [SerializeField] private string[] _rompibles = { "Cactus" };     // los tipos cuyo nombre empiece así revientan al tocarlos el coche
    [SerializeField] private AjustesRotura _rotura = new AjustesRotura();

    [Header("Tipos de decoración")]
    [SerializeField] private List<TipoDecoracion> _tipos = TiposPorDefecto();

    private struct Ocupado
    {
        public Vector2 Pos;
        public float Radio;
    }

    // Rejilla para comprobar rápido qué hay cerca sin recorrer todos los objetos
    private readonly Dictionary<Vector2Int, List<Ocupado>> _rejilla = new Dictionary<Vector2Int, List<Ocupado>>();
    private readonly Dictionary<TipoDecoracion, Material> _materiales = new Dictionary<TipoDecoracion, Material>();
    private Mesh[] _mallasRoca;
    private Transform _contenedor;
    private float _celda;

    private void Start()
    {
        Generar();
    }

    // Los tres tipos de partida. Se pueden cambiar o ampliar en el Inspector sin tocar código
    private static List<TipoDecoracion> TiposPorDefecto()
    {
        return new List<TipoDecoracion>
        {
            new TipoDecoracion("Roca grande", new Color(0.55f, 0.42f, 0.33f), 1f, 1.8f, 3.8f, 1f, 0.35f, 0.3f, true, 0.02f),
            new TipoDecoracion("Roca mediana", new Color(0.62f, 0.48f, 0.37f), 3f, 0.8f, 1.6f, 1f, 0.2f, 0.4f, true, 0.06f),
            new TipoDecoracion("Piedras", new Color(0.68f, 0.55f, 0.43f), 6f, 0.2f, 0.5f, 0.8f, 0.05f, 0.8f, false, 0.15f)
        };
    }

    // También se puede lanzar a mano desde el menú ⋮ del componente, con el juego en marcha
    [ContextMenu("Regenerar")]
    public void Generar()
    {
        if (!Preparar()) return;

        System.Random azar = new System.Random(_semilla);
        Bounds limites = _terreno.bounds;

        float minX = limites.min.x + _margenBorde;
        float maxX = limites.max.x - _margenBorde;
        float minZ = limites.min.z + _margenBorde;
        float maxZ = limites.max.z - _margenBorde;
        float alturaRayo = limites.max.y + 10f;
        float largoRayo = limites.size.y + 30f;

        int colocados = 0;
        for (int i = 0; i < _intentos && colocados < _maximoObjetos; i++)
        {
            float x = Mathf.Lerp(minX, maxX, (float)azar.NextDouble());
            float z = Mathf.Lerp(minZ, maxZ, (float)azar.NextDouble());

            if (EnZonaLibre(x, z)) continue;

            TipoDecoracion tipo = ElegirTipo(azar, out int indice);

            // ¿Estamos en una zona con cosas? Si no, solo sale algún objeto suelto
            if (azar.NextDouble() > Probabilidad(x, z, indice, tipo)) continue;

            float escala = Mathf.Lerp(tipo.EscalaMinima, tipo.EscalaMaxima, (float)azar.NextDouble());
            float radio = tipo.Radio * escala;

            // ¿Hay hueco? Se mira antes del rayo porque es más barato
            if (!HayHueco(new Vector2(x, z), radio)) continue;
            if (SitiosInteres.Instancia != null && SitiosInteres.Instancia.Ocupado(x, z, radio)) continue;   // nada encima de un salto o un hito

            // Colocamos sobre el suelo, y no en pendientes demasiado fuertes
            if (!Physics.Raycast(new Vector3(x, alturaRayo, z), Vector3.down, out RaycastHit golpe, largoRayo, _capaSuelo, QueryTriggerInteraction.Ignore)) continue;
            if (Vector3.Angle(golpe.normal, Vector3.up) > _pendienteMaxima) continue;

            Colocar(tipo, golpe, escala, azar);
            Registrar(new Vector2(golpe.point.x, golpe.point.z), radio);
            colocados++;
        }
    }

    // ---------- Preparación ----------

    private bool Preparar()
    {
        if (_tipos == null || _tipos.Count == 0) _tipos = TiposPorDefecto();

        if (_terreno == null)
        {
            TerrenoArena arena = FindFirstObjectByType<TerrenoArena>();
            if (arena != null) _terreno = arena.GetComponent<Collider>();
        }

        if (_terreno == null)
        {
            Debug.LogWarning("DispersorEntorno: no encuentro el terreno. Arrastra el TerrenoArena al campo Terreno.", this);
            return false;
        }

        if (_capaSuelo.value == 0) _capaSuelo = LayerMask.GetMask("Suelo");

        // El collider del terreno se crea en su Awake: nos aseguramos de que la física ya lo conozca
        Physics.SyncTransforms();

        Limpiar();
        _contenedor = new GameObject("Decoracion").transform;
        _contenedor.SetParent(transform, false);

        // Tamaño de las casillas de la rejilla: tiene que ser mayor que la distancia máxima entre dos objetos
        float radioMaximo = 0.5f;
        foreach (TipoDecoracion tipo in _tipos) radioMaximo = Mathf.Max(radioMaximo, tipo.Radio * tipo.EscalaMaxima);
        _celda = 2f * radioMaximo + _separacionExtra;

        return true;
    }

    // Borra lo colocado antes, para poder regenerar
    private void Limpiar()
    {
        if (_contenedor != null) Destroy(_contenedor.gameObject);
        _rejilla.Clear();
    }

    // ---------- Dónde sí y dónde no ----------

    private bool EnZonaLibre(float x, float z)
    {
        Vector2 diferencia = new Vector2(x, z) - _centroZonaLibre;
        return diferencia.sqrMagnitude < _radioZonaLibre * _radioZonaLibre;
    }

    // La ruleta: cada tipo ocupa un trozo proporcional a su peso
    private TipoDecoracion ElegirTipo(System.Random azar, out int indice)
    {
        float suma = 0f;
        foreach (TipoDecoracion tipo in _tipos) suma += tipo.Peso;

        float tirada = (float)azar.NextDouble() * suma;
        for (int i = 0; i < _tipos.Count; i++)
        {
            tirada -= _tipos[i].Peso;
            if (tirada <= 0f)
            {
                indice = i;
                return _tipos[i];
            }
        }

        indice = _tipos.Count - 1;
        return _tipos[indice];
    }

    // 1 dentro de una zona con cosas, bajando hasta la densidad "suelta" del tipo fuera de ella.
    // Cada tipo usa su propio ruido, así las rocas y los cactus no se agrupan en los mismos sitios
    private float Probabilidad(float x, float z, int indice, TipoDecoracion tipo)
    {
        float desfaseX = _semilla * 0.37f + indice * 53.1f + 5000f;
        float desfaseZ = _semilla * 0.91f + indice * 17.7f + 5000f;
        float ruido = Mathf.PerlinNoise((x + desfaseX) * _escalaGrupos, (z + desfaseZ) * _escalaGrupos);

        float dentro = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_umbralGrupo - _suavidadGrupo, _umbralGrupo + _suavidadGrupo, ruido));
        return Mathf.Lerp(tipo.DensidadFueraDeGrupos, 1f, dentro);
    }

    // ---------- Distancia entre objetos ----------

    private Vector2Int CasillaDe(Vector2 posicion)
    {
        return new Vector2Int(Mathf.FloorToInt(posicion.x / _celda), Mathf.FloorToInt(posicion.y / _celda));
    }

    // Solo hace falta mirar la casilla propia y las 8 vecinas
    private bool HayHueco(Vector2 posicion, float radio)
    {
        Vector2Int centro = CasillaDe(posicion);

        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!_rejilla.TryGetValue(new Vector2Int(centro.x + dx, centro.y + dz), out List<Ocupado> lista)) continue;

                foreach (Ocupado otro in lista)
                {
                    float minima = otro.Radio + radio + _separacionExtra;
                    if ((otro.Pos - posicion).sqrMagnitude < minima * minima) return false;
                }
            }
        }
        return true;
    }

    private void Registrar(Vector2 posicion, float radio)
    {
        Vector2Int casilla = CasillaDe(posicion);
        if (!_rejilla.TryGetValue(casilla, out List<Ocupado> lista))
        {
            lista = new List<Ocupado>();
            _rejilla[casilla] = lista;
        }
        lista.Add(new Ocupado { Pos = posicion, Radio = radio });
    }

    // ---------- Crear el objeto ----------

    private void Colocar(TipoDecoracion tipo, RaycastHit golpe, float escala, System.Random azar)
    {
        float giro = (float)azar.NextDouble() * 360f;

        // Entre "vertical" y "siguiendo la pendiente", según el tipo
        Vector3 arriba = Vector3.Slerp(Vector3.up, golpe.normal, tipo.AlinearConSuelo);
        Quaternion rotacion = Quaternion.FromToRotation(Vector3.up, arriba) * Quaternion.Euler(0f, giro, 0f);
        Vector3 posicion = golpe.point - arriba * (tipo.Hundir * escala);

        if (tipo.Prefab != null)
        {
            GameObject objeto = Instantiate(tipo.Prefab, posicion, rotacion, _contenedor);
            objeto.transform.localScale = tipo.Prefab.transform.localScale * escala;
            if (EsRompible(tipo)) objeto.AddComponent<CactusRompible>().Configurar(_rotura);
        }
        else
        {
            CrearRoca(tipo, posicion, rotacion, escala, azar);
        }
    }

    private bool EsRompible(TipoDecoracion tipo)
    {
        foreach (string nombre in _rompibles)
        {
            if (!string.IsNullOrEmpty(nombre) && tipo.Nombre.StartsWith(nombre, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void CrearRoca(TipoDecoracion tipo, Vector3 posicion, Quaternion rotacion, float escala, System.Random azar)
    {
        if (_mallasRoca == null) _mallasRoca = CrearMallasRoca(5);

        GameObject roca = new GameObject("Roca");
        roca.transform.SetParent(_contenedor, false);
        roca.transform.SetPositionAndRotation(posicion, rotacion);

        // Un poco aplastada o alargada, para que no todas sean redondas
        roca.transform.localScale = new Vector3(
            escala * Mathf.Lerp(0.85f, 1.25f, (float)azar.NextDouble()),
            escala * Mathf.Lerp(0.8f, 1.1f, (float)azar.NextDouble()),
            escala * Mathf.Lerp(0.85f, 1.25f, (float)azar.NextDouble()));

        roca.AddComponent<MeshFilter>().sharedMesh = _mallasRoca[azar.Next(_mallasRoca.Length)];

        MeshRenderer render = roca.AddComponent<MeshRenderer>();
        render.sharedMaterial = MaterialDe(tipo);
        render.shadowCastingMode = _proyectarSombras ? ShadowCastingMode.On : ShadowCastingMode.Off;

        if (tipo.ConColision)
        {
            SphereCollider colision = roca.AddComponent<SphereCollider>();
            colision.radius = 0.8f;
        }
    }

    // Un material por tipo (si no has puesto uno tuyo). GPU instancing para que cientos de rocas salgan baratas
    private Material MaterialDe(TipoDecoracion tipo)
    {
        if (_materialRocas != null) return _materialRocas;

        if (_materiales.TryGetValue(tipo, out Material existente)) return existente;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = new Material(shader) { color = tipo.Color, enableInstancing = true };
        material.SetColor("_BaseColor", tipo.Color);
        material.SetFloat("_Smoothness", 0f);
        material.SetFloat("_Glossiness", 0f);

        _materiales[tipo] = material;
        return material;
    }

    // ---------- Rocas generadas por código ----------

    // Varias formas distintas de roca: un icosaedro subdividido y deformado con ruido, sin suavizar (aspecto low-poly)
    private static Mesh[] CrearMallasRoca(int cantidad)
    {
        Mesh[] mallas = new Mesh[cantidad];
        for (int i = 0; i < cantidad; i++) mallas[i] = CrearMallaRoca(i * 7.3f + 1f);
        return mallas;
    }

    private static Mesh CrearMallaRoca(float desfase)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;

        Vector3[] vertices =
        {
            new Vector3(-1f,  t, 0f), new Vector3( 1f,  t, 0f), new Vector3(-1f, -t, 0f), new Vector3( 1f, -t, 0f),
            new Vector3(0f, -1f,  t), new Vector3(0f,  1f,  t), new Vector3(0f, -1f, -t), new Vector3(0f,  1f, -t),
            new Vector3( t, 0f, -1f), new Vector3( t, 0f,  1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f,  1f)
        };

        int[] caras =
        {
            0, 11, 5,  0, 5, 1,  0, 1, 7,  0, 7, 10,  0, 10, 11,
            1, 5, 9,  5, 11, 4,  11, 10, 2,  10, 7, 6,  7, 1, 8,
            3, 9, 4,  3, 4, 2,  3, 2, 6,  3, 6, 8,  3, 8, 9,
            4, 9, 5,  2, 4, 11,  6, 2, 10,  8, 6, 7,  9, 8, 1
        };

        List<Vector3> posiciones = new List<Vector3>();

        for (int c = 0; c < caras.Length; c += 3)
        {
            Vector3 a = vertices[caras[c]].normalized;
            Vector3 b = vertices[caras[c + 1]].normalized;
            Vector3 d = vertices[caras[c + 2]].normalized;

            // Cada triángulo se parte en 4, con los puntos medios empujados a la esfera
            Vector3 ab = ((a + b) * 0.5f).normalized;
            Vector3 bd = ((b + d) * 0.5f).normalized;
            Vector3 da = ((d + a) * 0.5f).normalized;

            AnadirTriangulo(posiciones, a, ab, da, desfase);
            AnadirTriangulo(posiciones, ab, b, bd, desfase);
            AnadirTriangulo(posiciones, da, bd, d, desfase);
            AnadirTriangulo(posiciones, ab, bd, da, desfase);
        }

        // Cada triángulo con sus propios vértices: así las normales salen "planas" y se ve facetado
        int[] indices = new int[posiciones.Count];
        for (int i = 0; i < indices.Length; i++) indices[i] = i;

        Mesh malla = new Mesh { name = "RocaGenerada" };
        malla.SetVertices(posiciones);
        malla.SetTriangles(indices, 0);
        malla.RecalculateNormals();
        malla.RecalculateBounds();
        return malla;
    }

    // Deforma los tres puntos según su posición (no al azar: así los vértices compartidos no se separan)
    private static void AnadirTriangulo(List<Vector3> lista, Vector3 a, Vector3 b, Vector3 c, float desfase)
    {
        a = Deformar(a, desfase);
        b = Deformar(b, desfase);
        c = Deformar(c, desfase);

        // Nos aseguramos de que el triángulo mire hacia fuera (en Unity, la cara visible va en sentido horario)
        Vector3 normal = Vector3.Cross(b - a, c - a);
        Vector3 centro = (a + b + c) / 3f;
        if (Vector3.Dot(normal, centro) < 0f)
        {
            Vector3 intercambio = b;
            b = c;
            c = intercambio;
        }

        lista.Add(a);
        lista.Add(b);
        lista.Add(c);
    }

    private static Vector3 Deformar(Vector3 direccion, float desfase)
    {
        float ruido = Mathf.PerlinNoise(direccion.x * 1.8f + desfase + 10f, direccion.y * 1.8f + 10f)
                    + Mathf.PerlinNoise(direccion.y * 1.8f + desfase + 20f, direccion.z * 1.8f + 20f);

        float radio = 0.7f + 0.3f * ruido;   // entre 0.7 y 1.3
        Vector3 punto = direccion * radio;
        punto.y *= 0.7f;                     // un poco aplastada: las rocas pesan
        return punto;
    }

    // ---------- Limpieza ----------

    private void OnDestroy()
    {
        foreach (Material material in _materiales.Values) if (material != null) Destroy(material);
        if (_mallasRoca != null) foreach (Mesh malla in _mallasRoca) if (malla != null) Destroy(malla);
    }

    // La zona sin decoración, visible al seleccionar el objeto en la escena
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Vector3 centro = new Vector3(_centroZonaLibre.x, transform.position.y, _centroZonaLibre.y);
        Gizmos.DrawWireSphere(centro, _radioZonaLibre);
    }
}
