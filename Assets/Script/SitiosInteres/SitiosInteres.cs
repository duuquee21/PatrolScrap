using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public class ModeloHito
{
    public string Nombre = "Hito_Arco";
    public GameObject Prefab;            // vacío = modelo provisional hecho por código
    public string Descripcion = "un arco de roca";
}

// Reparte por el desierto los saltos, hitos, animales, personas, coches averiados y tornados.
// Se pone en la escena con el menú PatrolScrap > Configurar sitios de interés.
// Los demás componentes de este objeto llevan cada sistema y sus ajustes.
[DefaultExecutionOrder(-50)]   // antes que TerrenoArena (que pide los saltos) y que DispersorEntorno (que respeta los sitios)
[RequireComponent(typeof(DetectorSalto), typeof(MapaTesoro), typeof(Pasajeros))]
[RequireComponent(typeof(Remolque), typeof(EncargosTaller), typeof(GestorTornados))]
public class SitiosInteres : MonoBehaviour
{
    [Header("Reparto por el mapa")]
    [SerializeField] private AjustesReparto _reparto = new AjustesReparto();

    [Header("Modelos (vacío = provisional hecho por código)")]
    [SerializeField] private GameObject _persona;
    [SerializeField] private GameObject _cocheAveriado;
    [SerializeField] private GameObject _camello;
    [SerializeField] private GameObject _buitre;
    [SerializeField] private GameObject _cofre;
    [SerializeField] private List<ModeloHito> _hitos = HitosPorDefecto();

    [Header("Botín")]
    [SerializeField] private GameObject _caja;                         // cajas junto a los hitos y tras los cañones
    [SerializeField] private Recolectable _prefabRecolectable;
    [SerializeField] private List<MaterialChatarra> _piezas = new List<MaterialChatarra>();   // todos los materiales menos el oro
    [SerializeField] private MaterialChatarra _oro;
    [SerializeField, Min(0)] private int _cajasPorHito = 3;

    [Header("Distancias")]
    [SerializeField] private float _alcanceBrujula = 350f;     // m a los que un sitio aparece en la brújula
    [SerializeField] private float _distanciaActiva = 450f;    // m: más lejos, los animales y las personas se apagan

    private class Contenido
    {
        public GameObject Objeto;
        public Vector3 Centro;
    }

    private readonly List<Contenido> _contenidos = new List<Contenido>();
    private List<Sitio> _sitios = new List<Sitio>();
    private bool _preparado;
    private float _proximaRevision;
    private HudConduccion _hud;

    private static int _capaSuelo;

    public static SitiosInteres Instancia { get; private set; }
    public static Rigidbody Coche { get; private set; }
    public static SalidaManager Salida { get; private set; }
    public static Cartera Cartera { get; private set; }

    public IReadOnlyList<Sitio> Sitios => _sitios;
    public IReadOnlyList<ModeloHito> Hitos => _hitos;
    public IReadOnlyList<MaterialChatarra> Piezas => _piezas;
    public MaterialChatarra Oro => _oro;
    public GameObject PrefabPersona => _persona;
    public GameObject PrefabCocheAveriado => _cocheAveriado;
    public GameObject PrefabCofre => _cofre;
    public GameObject PrefabCamello => _camello;
    public GameObject PrefabBuitre => _buitre;
    public float AlcanceBrujula => _alcanceBrujula;
    public HudConduccion Hud => _hud;
    public Vector3 Base { get; private set; }

    private static List<ModeloHito> HitosPorDefecto()
    {
        return new List<ModeloHito>
        {
            new ModeloHito { Nombre = "Hito_Esqueleto", Descripcion = "un esqueleto gigante" },
            new ModeloHito { Nombre = "Hito_Avioneta", Descripcion = "una avioneta estrellada" },
            new ModeloHito { Nombre = "Hito_Arco", Descripcion = "un arco de roca" }
        };
    }

    // ---------- Arranque ----------

    private void Awake()
    {
        Instancia = this;
        _capaSuelo = LayerMask.GetMask("Suelo");

        MotorCoche motor = FindFirstObjectByType<MotorCoche>();
        Coche = motor != null ? motor.GetComponent<Rigidbody>() : null;
        Salida = FindFirstObjectByType<SalidaManager>();
        Cartera = FindFirstObjectByType<Cartera>();
        _hud = FindFirstObjectByType<HudConduccion>();

        TiendaDestino tienda = FindFirstObjectByType<TiendaDestino>();
        ZonaBase zona = FindFirstObjectByType<ZonaBase>();
        Base = zona != null ? zona.transform.position : tienda != null ? tienda.transform.position : Vector3.zero;
    }

    private void OnDestroy()
    {
        if (Instancia != this) return;
        Instancia = null;
        Coche = null;
        Salida = null;
        Cartera = null;
    }

    // La llama TerrenoArena con las alturas recién calculadas, antes de crear la malla
    public void PrepararTerreno(float[] alturas, int celdas, float tamanoCelda, Vector3 origen, Vector2 centroBase, Func<float, float, float> altura)
    {
        float mitad = celdas * tamanoCelda * 0.5f;
        Vector2 esquina = new Vector2(origen.x - mitad, origen.z - mitad);

        _sitios = RepartoSitios.Calcular(_reparto, new Vector2(origen.x, origen.z), mitad, centroBase,
                                         esquina, tamanoCelda, _hitos.Count, altura);
        SaltoTerreno.Moldear(_sitios, alturas, celdas, tamanoCelda, esquina.x, esquina.y);
        _preparado = true;
    }

    // La usa DispersorEntorno para no poner rocas ni cactus encima de un sitio
    public bool Ocupado(float x, float z, float radio)
    {
        foreach (Sitio sitio in _sitios)
        {
            if (sitio.Ocupa(x, z, radio)) return true;
        }
        return false;
    }

    private void Start()
    {
        if (!_preparado || Coche == null)
        {
            Debug.LogWarning("SitiosInteres: falta el TerrenoArena o el coche en la escena.", this);
            enabled = false;
            return;
        }

        Physics.SyncTransforms();   // el terreno se acaba de crear: que la física ya lo conozca
        MarcasMapa.Nueva(IconoMapa.Base, null, Base, 0f, UiMinima.Claro);

        Pasajeros pasajeros = GetComponent<Pasajeros>();
        Remolque remolque = GetComponent<Remolque>();

        foreach (Sitio sitio in _sitios)
        {
            if (!Suelo(sitio.Centro.x, sitio.Centro.y, out RaycastHit golpe)) continue;
            Vector3 punto = golpe.point;

            switch (sitio.Tipo)
            {
                case TipoSitio.SaltoDuna:
                case TipoSitio.Canon:
                    CrearSalto(sitio, punto);
                    break;
                case TipoSitio.Hito:
                    CrearHito(sitio, punto);
                    break;
                case TipoSitio.Camellos:
                    Transform manada = NuevoContenido("Camellos", punto);
                    manada.gameObject.AddComponent<ManadaCamellos>().Crear(_camello, Random.Range(3, 6));
                    MarcasMapa.Nueva(IconoMapa.Camello, null, punto, _alcanceBrujula, UiMinima.Claro);
                    break;
                case TipoSitio.Averiado:
                    remolque.AnadirSitio(NuevoContenido("Averiado", punto));
                    break;
                case TipoSitio.Persona:
                    pasajeros.AnadirSitio(NuevoContenido("Persona", punto));
                    break;
            }
        }
    }

    private void Update()
    {
        // Apaga lo que está lejos: no se ve y ahorra animaciones y física
        if (Time.time < _proximaRevision) return;
        _proximaRevision = Time.time + 0.25f;

        foreach (Contenido contenido in _contenidos)
        {
            Vector3 diferencia = contenido.Centro - Coche.position;
            diferencia.y = 0f;
            bool cerca = diferencia.sqrMagnitude < _distanciaActiva * _distanciaActiva;
            if (contenido.Objeto.activeSelf != cerca) contenido.Objeto.SetActive(cerca);
        }
    }

    private Transform NuevoContenido(string nombre, Vector3 punto)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.transform.SetParent(transform, false);
        objeto.transform.SetPositionAndRotation(punto, Quaternion.identity);
        _contenidos.Add(new Contenido { Objeto = objeto, Centro = punto });
        return objeto.transform;
    }

    // ---------- Saltos e hitos ----------

    private void CrearSalto(Sitio sitio, Vector3 punto)
    {
        bool canon = sitio.Tipo == TipoSitio.Canon;
        Vector3 delante = new Vector3(sitio.Direccion.x, 0f, sitio.Direccion.y);
        Vector3 derecha = new Vector3(delante.z, 0f, -delante.x);
        Transform contenido = NuevoContenido(canon ? "Canon" : "SaltoDuna", punto);

        // Un banderín a cada lado del borde (en el cañón, en los dos bordes)
        float borde = canon ? SaltoTerreno.HuecoCanon * 0.5f : 0f;
        for (int extremo = canon ? -1 : 1; extremo <= 1; extremo += 2)
        {
            for (int lado = -1; lado <= 1; lado += 2)
            {
                Vector3 pie = punto + delante * (borde * extremo) + derecha * (lado * (SaltoTerreno.MedioAncho - 0.5f));
                if (!Suelo(pie.x, pie.z, out RaycastHit golpe)) continue;

                GameObject banderin = ModelosProvisionales.Banderin();
                banderin.transform.SetParent(contenido, false);
                banderin.transform.SetPositionAndRotation(golpe.point,
                    Quaternion.LookRotation(delante) * Quaternion.Euler(0f, lado < 0 ? 180f : 0f, 0f));
            }
        }

        // El premio por pasar el cañón: una caja a cada lado, al final de la bajada
        if (canon)
        {
            CrearCaja(punto + delante * 58f + derecha * 5f);
            CrearCaja(punto - delante * 58f - derecha * 5f);
        }

        MarcasMapa.Nueva(IconoMapa.Salto, null, punto, _alcanceBrujula, canon ? UiMinima.Ambar : UiMinima.Claro);
    }

    private void CrearHito(Sitio sitio, Vector3 punto)
    {
        ModeloHito modelo = _hitos[sitio.Variante];
        GameObject objeto = ModeloPiezas.Crear(modelo.Prefab, () => ModelosProvisionales.Hito(modelo.Nombre),
                                               punto, Quaternion.Euler(0f, Random.value * 360f, 0f), transform);
        objeto.name = modelo.Nombre;

        // Unos buitres volando encima, que se ven de lejos, y otros en el suelo, que se espantan
        Transform contenido = NuevoContenido("Buitres", punto);
        contenido.gameObject.AddComponent<Bandada>().Crear(_buitre, Random.Range(2, 5), Random.Range(0, 4), 18f);

        for (int i = 0; i < _cajasPorHito; i++)
        {
            float angulo = Random.value * Mathf.PI * 2f;
            CrearCaja(punto + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * Random.Range(20f, 27f));
        }

        MarcasMapa.Nueva(IconoMapa.Hito, null, punto, _alcanceBrujula, UiMinima.Claro);
    }

    private void CrearCaja(Vector3 punto)
    {
        if (_caja == null || !Suelo(punto.x, punto.z, out RaycastHit golpe)) return;
        GameObject caja = Instantiate(_caja, golpe.point, Quaternion.Euler(0f, Random.value * 360f, 0f), transform);

        // El origen de la caja no tiene por qué estar en su base: se sube hasta que se apoya
        Renderer render = caja.GetComponentInChildren<Renderer>();
        if (render != null) caja.transform.position += Vector3.up * (golpe.point.y - render.bounds.min.y);
    }

    // ---------- Para los demás sistemas ----------

    // El punto del terreno en esas coordenadas
    public static bool Suelo(float x, float z, out RaycastHit golpe)
    {
        return Physics.Raycast(new Vector3(x, 200f, z), Vector3.down, out golpe, 400f, _capaSuelo, QueryTriggerInteraction.Ignore);
    }

    // Aviso corto bajo la brújula, con iconos: Avisar(Ambar, IconoMapa.Salto, "23 m  +15 $")
    public static void Avisar(Color color, params object[] partes)
    {
        if (Instancia != null && Instancia._hud != null) Instancia._hud.Avisar(color, partes);
    }

    // Lanza una pieza recogible hacia arriba, como las de los coches que se rompen
    public void SoltarPieza(MaterialChatarra tipo, Vector3 desde, float empuje)
    {
        if (tipo == null || _prefabRecolectable == null) return;
        Recolectable pieza = Instantiate(_prefabRecolectable, desde, Quaternion.identity);
        pieza.Configurar(tipo);
        Vector3 lado = Random.insideUnitSphere * empuje;
        pieza.Lanzar(new Vector3(lado.x, 6f + Random.value * 3f, lado.z));
    }

    // "ne": hacia dónde queda, visto desde la base
    public string RumboDesdeBase(Vector3 punto)
    {
        Vector3 d = punto - Base;
        float grados = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
        return Rumbos[Mathf.RoundToInt(grados / 45f) % 8];
    }

    private static readonly string[] Rumbos =
    {
        "n", "ne", "e", "se", "s", "so", "o", "no"
    };

    // ---------- Pruebas (clic derecho en el título del componente, con el juego en marcha) ----------

    [ContextMenu("TEST: ir al salto de duna más cercano")] private void ProbarDuna() => IrASitio(TipoSitio.SaltoDuna);
    [ContextMenu("TEST: ir al cañón más cercano")] private void ProbarCanon() => IrASitio(TipoSitio.Canon);
    [ContextMenu("TEST: ir al hito más cercano")] private void ProbarHito() => IrASitio(TipoSitio.Hito);
    [ContextMenu("TEST: ir a los camellos más cercanos")] private void ProbarCamellos() => IrASitio(TipoSitio.Camellos);
    [ContextMenu("TEST: ir a la persona más cercana")] private void ProbarPersona() => IrASitio(TipoSitio.Persona);
    [ContextMenu("TEST: ir al coche averiado más cercano")] private void ProbarAveriado() => IrASitio(TipoSitio.Averiado);

    [ContextMenu("TEST: ir al tornado más cercano")]
    private void ProbarTornado()
    {
        if (Application.isPlaying && GetComponent<GestorTornados>().MasCercano(out Vector3 punto)) Llevar(punto, Vector3.forward, 45f);
    }

    [ContextMenu("TEST: conseguir un mapa del tesoro")]
    private void ProbarMapa()
    {
        if (Application.isPlaying) GetComponent<MapaTesoro>().Conseguir();
    }

    [ContextMenu("TEST: ir al tesoro")]
    private void ProbarTesoro()
    {
        if (Application.isPlaying && GetComponent<MapaTesoro>().Destino(out Vector3 punto)) Llevar(punto, Vector3.forward, 14f);
    }

    private void IrASitio(TipoSitio tipo)
    {
        if (!Application.isPlaying) return;

        Sitio mejor = null;
        float menor = float.MaxValue;
        foreach (Sitio sitio in _sitios)
        {
            if (sitio.Tipo != tipo) continue;
            float d = (sitio.Centro - new Vector2(Coche.position.x, Coche.position.z)).sqrMagnitude;
            if (d < menor) { menor = d; mejor = sitio; }
        }
        if (mejor == null) return;

        Vector3 delante = mejor.EsSalto ? new Vector3(mejor.Direccion.x, 0f, mejor.Direccion.y) : Vector3.forward;
        Llevar(new Vector3(mejor.Centro.x, 0f, mejor.Centro.y), delante, mejor.EsSalto ? 110f : mejor.Radio + 8f);
    }

    // Deja el coche a esa distancia del punto, mirando hacia él
    private void Llevar(Vector3 punto, Vector3 delante, float distancia)
    {
        Vector3 destino = punto - delante * distancia;
        if (!Suelo(destino.x, destino.z, out RaycastHit golpe)) return;

        Coche.linearVelocity = Vector3.zero;
        Coche.angularVelocity = Vector3.zero;
        Coche.position = golpe.point + Vector3.up * 1.5f;
        Coche.rotation = Quaternion.LookRotation(delante);
        Physics.SyncTransforms();

        CamaraSprung camara = FindFirstObjectByType<CamaraSprung>();
        if (camara != null) camara.Recolocar();
    }
}
