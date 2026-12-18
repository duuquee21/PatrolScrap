using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Minimapa redondo (abajo a la izquierda, encima de los inclinómetros) y mapa grande con M / Select del mando.
// Sigue la guía de mapas para conducir: gira con el coche (o norte arriba), se aleja con la velocidad, fondo con
// contraste sobre la arena, pocos iconos, marca propia con ruta y flecha de borde, y mapa grande que se descubre
// conduciendo.
// No es un dibujo: son cámaras que miran el mundo de verdad, así se ven las siluetas y los colores de lo que hay
// (hitos, coches, camellos, rocas...) y despiertan la curiosidad.
//   - Minimapa: cámara en perspectiva, inclinada, que sigue al coche y gira con él. Con volumen y sombras.
//   - Mapa grande: el desierto entero visto desde arriba, con el norte arriba.
//   - Encima, solo lo imprescindible: tu coche, el rastro de la salida, la base (o una flecha hacia ella) y el norte.
// Se añade solo al objeto del HUD al cargar la escena; si lo pones tú a mano, se respetan tus ajustes.
public class Minimapa : MonoBehaviour
{
    [Header("Minimapa")]
    [SerializeField] private float _diametro = 240f;                    // px sobre 1920 x 1080 (≈ 2,2 % de la pantalla)
    [SerializeField] private Vector2 _margen = new Vector2(48f, 232f);  // de la esquina de abajo a la izquierda al borde del círculo
    [SerializeField] private bool _norteArriba = false;                 // false = gira con el coche, como un GPS
    [SerializeField] private Key _teclaTamano = Key.N;                  // normal → grande → oculto
    [SerializeField] private float _escalaGrande = 1.35f;

    [Header("Zoom según la velocidad")]
    [SerializeField] private float _metrosParado = 110f;                // ancho del terreno que se ve parado
    [SerializeField] private float _metrosRapido = 240f;                // ... y a toda velocidad: las curvas llegan con aviso
    [SerializeField] private float _velocidadZoomMaximo = 28f;          // m/s a los que ya se ve lo máximo

    [Header("Legibilidad")]
    [SerializeField, Range(0.5f, 1f)] private float _brilloVista = 0.8f;   // oscurece un poco la arena: que no se pierda sobre la arena
    [SerializeField, Range(0.3f, 1f)] private float _alfaSinRuta = 0.8f;   // más tenue si no hay marca: se conduce mirando el desierto
    [SerializeField, Range(30f, 90f)] private float _inclinacion = 58f; // 90 = cenital; menos = más 3D
    [SerializeField, Range(15f, 60f)] private float _campoVision = 35f;
    [SerializeField] private float _adelanto = 18f;                     // m: se ve más por delante que por detrás
    [SerializeField] private float _suavizadoGiro = 5f;
    [SerializeField] private int _resolucion = 512;
    [SerializeField] private bool _sombras = true;

    [Header("Mapa grande")]
    [SerializeField] private Key _tecla = Key.M;                        // en el mando, Select (View)
    [SerializeField] private float _ladoMapaGrande = 880f;
    [SerializeField] private int _resolucionObjetos = 1024;             // la foto de los objetos de lo que se ve
    [SerializeField] private float _metrosAlAbrir = 300f;               // ancho visible al abrirlo, centrado en el coche
    [SerializeField] private float _metrosMinimos = 90f;                // zoom máximo
    [SerializeField] private bool _pausarConMapa = true;

    [Header("Relieve del mapa grande (arena limpia)")]
    [SerializeField] private float _metrosPorPixel = 0.5f;
    [SerializeField] private float _exagerarRelieve = 1.6f;
    [SerializeField] private float _curvasCada = 3f;                    // m entre curvas de nivel (0 = sin curvas)
    [SerializeField] private Color _arenaClara = new Color(0.95f, 0.86f, 0.68f);
    [SerializeField] private Color _arenaSombra = new Color(0.80f, 0.67f, 0.49f);

    [Header("Rastro")]
    [SerializeField] private Color _colorRastro = new Color(0.99f, 0.97f, 0.93f, 0.9f);
    [SerializeField] private float _grosorRastro = 3f;
    [SerializeField] private float _pasoRastro = 2f;                    // m entre puntos

    [Header("Marca del jugador")]
    [SerializeField] private Color _colorMarca = new Color(0.95f, 0.62f, 0.18f);
    [SerializeField] private float _radioLlegada = 15f;                 // m: al llegar, la marca se quita sola

    [Header("Mapa que se descubre conduciendo")]
    [SerializeField] private bool _descubrir = true;
    [SerializeField] private float _radioDescubierto = 110f;            // m alrededor de por donde pasas
    [SerializeField] private float _distanciaVerHitos = 320f;           // m: los hitos se ven de lejos y se dibujan antes
    [SerializeField] private int _resolucionNiebla = 256;
    [SerializeField] private Color _colorNiebla = new Color(0.86f, 0.77f, 0.60f);

    [Header("Fondo (lo que no es terreno)")]
    [SerializeField] private Color _colorFondo = new Color(0.62f, 0.50f, 0.36f);

    private static readonly Color Claro = new Color(0.98f, 0.96f, 0.92f);
    private static readonly Color Sombra = new Color(0f, 0f, 0f, 0.35f);

    private HudConduccion _hud;
    private Transform _coche;
    private SalidaManager _salida;
    private Vector3 _base;
    private Vector3 _centroMapa;
    private float _ladoMundo;            // m del cuadrado que cubre el mapa grande
    private float _alturaMax;
    private bool _listo;

    // Cámaras
    private Camera _camMini, _camGrande;
    private RenderTexture _rtMini, _rtGrande;
    private Texture2D _relieve;
    private float _rumboSuave;
    private bool _nieblaEscena;
    private Rigidbody _cuerpo;
    private float _metrosVista;
    private int _tamano;               // 0 normal, 1 grande, 2 oculto

    // Marca del jugador
    private bool _hayMarca;
    private Vector3 _marca;
    private MarcaMapa _marcaBrujula;
    private readonly List<Vector2> _rutaVista = new List<Vector2>();
    private LineaUI _rutaMini;
    private Image _marcaMini, _marcaGrande;
    private RectTransform _flechaMarca;
    private CanvasGroup _grupoMini;
    private RectTransform _raizMini, _marcoGrande;
    private Vector2 _ratonAlPulsar;

    // Lo descubierto
    private Texture2D _nieblaTex;
    private Color32[] _nieblaPix;
    private bool _nieblaSucia;
    private Vector3 _ultimoDescubierto = new Vector3(float.MaxValue, 0f, 0f);
    private readonly HashSet<Sitio> _hitosVistos = new HashSet<Sitio>();
    private float _distanciaSombras = -1f;

    // Rastro (en el mundo)
    private readonly List<Vector3> _rastro = new List<Vector3>();
    private readonly List<Vector2> _rastroVistaMini = new List<Vector2>();
    private readonly List<Vector2> _rastroVistaGrande = new List<Vector2>();
    private Vector3 _ultimoPunto;
    private bool _hayUltimo;

    // Minimapa
    private GameObject _mini;
    private RectTransform _flechaBase, _casita, _cocheMini;
    private Image _baseMini;
    private Text _norte;
    private LineaUI _lineaMini;

    // Mapa grande
    private GameObject _grande;
    private Canvas _lienzoGrande;
    private RectTransform _fondoGrande, _encimaGrande, _cocheGrande;
    private Image _baseGrande;
    private RawImage _objetos, _sombraObjetos;
    private LineaUI _lineaGrande;
    private Vector2 _vistaCentro;      // m (X, Z) del centro de lo que se ve
    private float _vistaMetros;        // m de ancho de lo que se ve
    private bool _abierto;
    private float _escalaTiempo = 1f;

    // ---------------------------------------------------------------- arranque

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        Poner();
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
    }

    private static void AlCargar(Scene escena, LoadSceneMode modo) => Poner();

    private static void Poner()
    {
        if (FindFirstObjectByType<Minimapa>() != null) return;
        HudConduccion hud = FindFirstObjectByType<HudConduccion>();
        if (hud == null || FindFirstObjectByType<TerrenoArena>() == null) return;
        hud.gameObject.AddComponent<Minimapa>();
    }

    private void Start()
    {
        _hud = GetComponent<HudConduccion>();
        if (_hud == null) _hud = FindFirstObjectByType<HudConduccion>();

        MotorCoche motor = FindFirstObjectByType<MotorCoche>();
        TerrenoArena terreno = FindFirstObjectByType<TerrenoArena>();
        Renderer render = terreno != null ? terreno.GetComponent<Renderer>() : null;
        if (motor == null || render == null)
        {
            enabled = false;
            return;
        }
        _coche = motor.transform;
        _cuerpo = motor.GetComponent<Rigidbody>();
        _metrosVista = _metrosParado;

        ZonaBase zona = FindFirstObjectByType<ZonaBase>();
        TiendaDestino tienda = FindFirstObjectByType<TiendaDestino>();
        _base = zona != null ? zona.transform.position : tienda != null ? tienda.transform.position : Vector3.zero;

        _salida = FindFirstObjectByType<SalidaManager>();
        if (_salida != null) _salida.NuevaSalida += BorrarRastro;

        Bounds limites = render.bounds;
        _centroMapa = limites.center;
        _ladoMundo = Mathf.Max(limites.size.x, limites.size.z);
        _alturaMax = limites.max.y;
        _rumboSuave = Rumbo();

        GenerarRelieve(terreno);
        CrearNiebla();
        CrearCamaras();
        ConstruirMinimapa();
        ConstruirMapaGrande();

        RenderPipelineManager.beginCameraRendering += AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering += DespuesDeRenderizar;
        _listo = true;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering -= DespuesDeRenderizar;
        if (_salida != null) _salida.NuevaSalida -= BorrarRastro;
        if (_abierto) Time.timeScale = _escalaTiempo;
        if (_rtMini != null) _rtMini.Release();
        if (_rtGrande != null) _rtGrande.Release();
        if (_relieve != null) Destroy(_relieve);
        if (_nieblaTex != null) Destroy(_nieblaTex);
        if (_marcaBrujula != null) MarcasMapa.Quitar(_marcaBrujula);
    }

    // ---------------------------------------------------------------- cámaras

    private void CrearCamaras()
    {
        int capas = ~LayerMask.GetMask("UI");

        _rtMini = new RenderTexture(_resolucion, _resolucion, 24) { antiAliasing = 4, name = "Minimapa" };
        _camMini = NuevaCamara("CamaraMinimapa", _rtMini, capas);
        _camMini.fieldOfView = _campoVision;
        _camMini.farClipPlane = 900f;

        // El mapa grande fotografía solo los objetos (sin el terreno) sobre fondo transparente
        int lado = Mathf.Clamp(_resolucionObjetos, 256, 4096);
        _rtGrande = new RenderTexture(lado, lado, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "MapaGrande" };
        _camGrande = NuevaCamara("CamaraMapaGrande", _rtGrande, capas & ~LayerMask.GetMask("Suelo"));
        _camGrande.backgroundColor = new Color(0f, 0f, 0f, 0f);
        _camGrande.orthographic = true;
        _camGrande.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // norte arriba
        _camGrande.nearClipPlane = 1f;
        _camGrande.farClipPlane = _alturaMax + 600f;
        _camGrande.enabled = false;
    }

    private Camera NuevaCamara(string nombre, RenderTexture destino, int capas)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.transform.SetParent(transform, false);
        Camera cam = objeto.AddComponent<Camera>();
        cam.targetTexture = destino;
        cam.cullingMask = capas;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = _colorFondo;
        cam.depth = -10f;
        cam.allowHDR = false;

        UniversalAdditionalCameraData datos = cam.GetUniversalAdditionalCameraData();
        if (datos != null)
        {
            datos.renderShadows = _sombras;
            datos.renderPostProcessing = false;
            datos.antialiasing = AntialiasingMode.None;
            datos.requiresDepthOption = CameraOverrideOption.Off;
            datos.requiresColorOption = CameraOverrideOption.Off;
        }
        return cam;
    }

    // Sin niebla (desde arriba lo taparía todo) y con sombras a más distancia, solo para estas cámaras
    private void AntesDeRenderizar(ScriptableRenderContext contexto, Camera cam)
    {
        if (cam != _camMini && cam != _camGrande) return;
        _nieblaEscena = RenderSettings.fog;
        RenderSettings.fog = false;

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            _distanciaSombras = urp.shadowDistance;
            urp.shadowDistance = 420f;
        }
    }

    private void DespuesDeRenderizar(ScriptableRenderContext contexto, Camera cam)
    {
        if (cam != _camMini && cam != _camGrande) return;
        RenderSettings.fog = _nieblaEscena;
        if (_distanciaSombras >= 0f && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            urp.shadowDistance = _distanciaSombras;
        _distanciaSombras = -1f;
    }

    // ---------------------------------------------------------------- rastro

    private void BorrarRastro()
    {
        _rastro.Clear();
        _hayUltimo = false;
    }

    private void ApuntarRastro()
    {
        if (_salida != null && !_salida.Explorando) { _hayUltimo = false; return; }

        Vector3 p = _coche.position;
        if (_hayUltimo && (p - _ultimoPunto).sqrMagnitude < _pasoRastro * _pasoRastro) return;

        // Un salto de más de 25 m es una recolocación: corta la línea
        if (_hayUltimo && (p - _ultimoPunto).sqrMagnitude > 625f) _rastro.Add(new Vector3(float.NaN, 0f, 0f));
        _rastro.Add(p);
        _ultimoPunto = p;
        _hayUltimo = true;

        if (_rastro.Count > 12000)
        {
            for (int i = 6000; i > 0; i -= 2) _rastro.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- bucle

    private void Update()
    {
        if (!_listo) return;

        bool hudVisible = _hud != null && _hud.isActiveAndEnabled;
        bool explorando = _salida == null || _salida.Explorando;

        LeerTecla(hudVisible && explorando);
        if (_abierto && (!hudVisible || !explorando)) Cerrar();
        ApuntarRastro();
        Descubrir();
        ComprobarLlegada();

        bool verMini = hudVisible && !_abierto && _tamano != 2;
        _mini.SetActive(verMini);
        _camMini.enabled = verMini;
    }

    // Después de que el coche y la cámara del juego se hayan movido
    private void LateUpdate()
    {
        if (!_listo) return;
        if (_camMini.enabled) ActualizarMinimapa(Time.unscaledDeltaTime);
        if (_abierto) ActualizarMapaGrande();
    }

    private void LeerTecla(bool puedeAbrir)
    {
        Keyboard teclado = Keyboard.current;
        Gamepad mando = Gamepad.current;
        bool pulsado = (teclado != null && teclado[_tecla].wasPressedThisFrame) ||
                       (mando != null && mando.selectButton.wasPressedThisFrame);
        bool atras = (teclado != null && teclado.escapeKey.wasPressedThisFrame) ||
                     (mando != null && mando.buttonEast.wasPressedThisFrame);

        if (_abierto && (pulsado || atras)) Cerrar();
        else if (!_abierto && pulsado && puedeAbrir) Abrir();

        // Tamaño del minimapa: normal, grande u oculto
        if (!_abierto && teclado != null && teclado[_teclaTamano].wasPressedThisFrame)
        {
            _tamano = (_tamano + 1) % 3;
            _raizMini.localScale = Vector3.one * (_tamano == 1 ? _escalaGrande : 1f);
        }
    }

    private float Rumbo()
    {
        Vector3 f = _coche.forward;
        return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;   // 0 = norte (+Z), 90 = este
    }

    private static Vector2 Girar(Vector2 v, float grados)
    {
        float r = grados * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private void ActualizarMinimapa(float dt)
    {
        float radio = _diametro * 0.5f;
        float rumbo = Rumbo();
        _rumboSuave = Mathf.LerpAngle(_rumboSuave, rumbo, 1f - Mathf.Exp(-_suavizadoGiro * dt));
        float giroMapa = _norteArriba ? 0f : _rumboSuave;

        // Zoom según la velocidad: rápido, se ve más lejos
        float velocidad = 0f;
        if (_cuerpo != null)
        {
            Vector3 vel = _cuerpo.linearVelocity;
            velocidad = new Vector2(vel.x, vel.z).magnitude;
        }
        float metros = Mathf.Lerp(_metrosParado, _metrosRapido, Mathf.Clamp01(velocidad / Mathf.Max(1f, _velocidadZoomMaximo)));
        _metrosVista = Mathf.Lerp(_metrosVista, metros, 1f - Mathf.Exp(-1.5f * dt));

        // La cámara va detrás y por encima, mirando un poco por delante del coche
        float distancia = _metrosVista / (2f * Mathf.Tan(_campoVision * 0.5f * Mathf.Deg2Rad));
        Quaternion giro = Quaternion.Euler(_inclinacion, giroMapa, 0f);
        float adelanto = _adelanto * _metrosVista / _metrosParado;
        Vector3 objetivo = _coche.position + Quaternion.Euler(0f, _rumboSuave, 0f) * Vector3.forward * adelanto;
        _camMini.transform.SetPositionAndRotation(objetivo - giro * Vector3.forward * distancia, giro);
        _camMini.fieldOfView = _campoVision;

        // Coche: donde cae en la imagen, girado lo que le falte al mapa por alcanzarle
        _cocheMini.anchoredPosition = EnMini(_coche.position, out _);
        _cocheMini.localRotation = Quaternion.Euler(0f, 0f, giroMapa - rumbo);

        _norte.rectTransform.anchoredPosition = Girar(new Vector2(0f, radio + 15f), giroMapa);

        // Base y marca: dentro, su icono; fuera, una flecha en el borde
        Senalar(_base, _baseMini, _flechaBase, _casita, giroMapa, true);
        Senalar(_marca, _marcaMini, _flechaMarca, null, giroMapa, _hayMarca);

        // Rastro: solo lo cercano, proyectado con la cámara
        _rastroVistaMini.Clear();
        float alcance = _metrosVista * 1.2f;
        Vector3 c = _coche.position;
        bool corte = true;
        foreach (Vector3 punto in _rastro)
        {
            if (float.IsNaN(punto.x) || (punto - c).sqrMagnitude > alcance * alcance)
            {
                if (!corte) _rastroVistaMini.Add(new Vector2(float.NaN, float.NaN));
                corte = true;
                continue;
            }
            Vector3 v = _camMini.WorldToViewportPoint(punto + Vector3.up * 0.3f);
            if (v.z <= 0f) continue;
            _rastroVistaMini.Add(new Vector2(v.x, v.y));
            corte = false;
        }
        if (!corte)
        {
            Vector3 vc = _camMini.WorldToViewportPoint(c + Vector3.up * 0.3f);
            _rastroVistaMini.Add(new Vector2(vc.x, vc.y));
        }
        _lineaMini.SetVerticesDirty();

        // Ruta a la marca: línea discontinua desde el coche
        _rutaVista.Clear();
        if (_hayMarca)
        {
            Vector3 hasta = _marca - c;
            float largo = Mathf.Min(new Vector2(hasta.x, hasta.z).magnitude, alcance);
            Vector3 dir = hasta.normalized;
            for (float d = 3f; d < largo; d += 7f)
            {
                Vector3 a = _camMini.WorldToViewportPoint(c + dir * d + Vector3.up * 0.5f);
                Vector3 b = _camMini.WorldToViewportPoint(c + dir * Mathf.Min(d + 4f, largo) + Vector3.up * 0.5f);
                if (a.z <= 0f || b.z <= 0f) continue;
                _rutaVista.Add(new Vector2(a.x, a.y));
                _rutaVista.Add(new Vector2(b.x, b.y));
                _rutaVista.Add(new Vector2(float.NaN, float.NaN));
            }
        }
        _rutaMini.SetVerticesDirty();

        _grupoMini.alpha = Mathf.MoveTowards(_grupoMini.alpha, _hayMarca ? 1f : _alfaSinRuta, dt * 2f);
    }

    // Un punto con icono dentro del círculo, o con una flecha en el borde si queda fuera
    private void Senalar(Vector3 punto, Image icono, RectTransform flecha, RectTransform iconoFlecha, float giroMapa, bool activo)
    {
        if (!activo)
        {
            icono.gameObject.SetActive(false);
            flecha.gameObject.SetActive(false);
            return;
        }

        float radio = _diametro * 0.5f;
        Vector2 enImagen = EnMini(punto, out bool delante);
        bool dentro = delante && enImagen.magnitude <= radio - 14f;
        icono.gameObject.SetActive(dentro);
        flecha.gameObject.SetActive(!dentro);
        if (dentro)
        {
            icono.rectTransform.anchoredPosition = enImagen;
            return;
        }
        Vector2 dir = Girar(new Vector2(punto.x - _coche.position.x, punto.z - _coche.position.z), giroMapa).normalized;
        flecha.anchoredPosition = dir * (radio + 2f);
        flecha.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        if (iconoFlecha != null) iconoFlecha.rotation = Quaternion.identity;
    }

    // ---------------------------------------------------------------- marca del jugador

    private void PonerMarca(Vector3 punto)
    {
        if (SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) punto = golpe.point;
        _marca = punto;
        _hayMarca = true;
        if (_marcaBrujula == null) _marcaBrujula = MarcasMapa.Nueva(IconoMapa.Hito, null, punto, 0f, _colorMarca);
        _marcaBrujula.Posicion = punto;
        _marcaBrujula.Visible = true;
    }

    private void QuitarMarca()
    {
        _hayMarca = false;
        if (_marcaBrujula != null) _marcaBrujula.Visible = false;
    }

    private void ComprobarLlegada()
    {
        if (!_hayMarca) return;
        Vector3 d = _marca - _coche.position;
        if (new Vector2(d.x, d.z).magnitude > _radioLlegada) return;
        QuitarMarca();
        SitiosInteres.Avisar("has llegado a tu marca", _colorMarca);
    }

    // ---------------------------------------------------------------- lo descubierto

    private void CrearNiebla()
    {
        int n = Mathf.Clamp(_resolucionNiebla, 64, 1024);
        _nieblaTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        _nieblaPix = new Color32[n * n];
        byte tapado = (byte)(_descubrir ? 255 : 0);
        for (int i = 0; i < _nieblaPix.Length; i++) _nieblaPix[i] = new Color32(255, 255, 255, tapado);
        if (_descubrir) Destapar(_base, _radioDescubierto * 1.4f);
        _nieblaSucia = true;
    }

    private void Descubrir()
    {
        if (!_descubrir || _nieblaPix == null) return;

        Vector3 p = _coche.position;
        if ((p - _ultimoDescubierto).sqrMagnitude > 25f)
        {
            Destapar(p, _radioDescubierto);
            _ultimoDescubierto = p;
        }

        // Los hitos se ven desde lejos: en cuanto entran a la vista, se dibujan en el mapa
        SitiosInteres sitios = SitiosInteres.Instancia;
        if (sitios == null) return;
        foreach (Sitio sitio in sitios.Sitios)
        {
            if (sitio.Tipo != TipoSitio.Hito || _hitosVistos.Contains(sitio)) continue;
            Vector2 d = sitio.Centro - new Vector2(p.x, p.z);
            if (d.sqrMagnitude > _distanciaVerHitos * _distanciaVerHitos) continue;
            _hitosVistos.Add(sitio);
            Destapar(new Vector3(sitio.Centro.x, 0f, sitio.Centro.y), Mathf.Max(45f, sitio.Radio + 20f));
        }
    }

    // Borra la niebla en un círculo con el borde suave
    private void Destapar(Vector3 centro, float radio)
    {
        int n = _nieblaTex.width;
        float pxPorMetro = n / _ladoMundo;
        Vector2 uv = Uv(centro);
        float cx = uv.x * n, cz = uv.y * n, r = radio * pxPorMetro, borde = Mathf.Max(2f, r * 0.35f);
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(cx + r));
        int z0 = Mathf.Max(0, Mathf.FloorToInt(cz - r)), z1 = Mathf.Min(n - 1, Mathf.CeilToInt(cz + r));

        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (z + 0.5f - cz) * (z + 0.5f - cz));
                if (d > r) continue;
                byte alfa = (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r - borde, r, d)));
                int i = z * n + x;
                if (alfa < _nieblaPix[i].a)
                {
                    _nieblaPix[i].a = alfa;
                    _nieblaSucia = true;
                }
            }
        }
    }

    // Posición en el círculo (px desde el centro) de un punto del mundo
    private Vector2 EnMini(Vector3 punto, out bool delante)
    {
        Vector3 v = _camMini.WorldToViewportPoint(punto);
        delante = v.z > 0f;
        return new Vector2(v.x - 0.5f, v.y - 0.5f) * _diametro;
    }

    // ---------------------------------------------------------------- mapa grande

    private void Abrir()
    {
        _vistaCentro = new Vector2(_coche.position.x, _coche.position.z);
        _vistaMetros = Mathf.Min(_metrosAlAbrir, _ladoMundo);
        _abierto = true;
        _grande.SetActive(true);
        _camGrande.enabled = true;
        if (_pausarConMapa)
        {
            _escalaTiempo = Time.timeScale;
            Time.timeScale = 0f;
        }
        ActualizarMapaGrande();
    }

    private void Cerrar()
    {
        _abierto = false;
        _grande.SetActive(false);
        _camGrande.enabled = false;
        if (_pausarConMapa) Time.timeScale = _escalaTiempo > 0f ? _escalaTiempo : 1f;
    }

    private Vector2 Uv(Vector3 punto)
    {
        return new Vector2((punto.x - _centroMapa.x) / _ladoMundo + 0.5f, (punto.z - _centroMapa.z) / _ladoMundo + 0.5f);
    }

    private void ActualizarMapaGrande()
    {
        MoverVista(Time.unscaledDeltaTime);
        LeerMarca();
        if (_nieblaSucia)
        {
            _nieblaTex.SetPixels32(_nieblaPix);
            _nieblaTex.Apply();
            _nieblaSucia = false;
        }

        // El terreno entero, escalado y desplazado según el zoom
        float ppm = _ladoMapaGrande / _vistaMetros;
        Vector2 tam = Vector2.one * (_ladoMundo * ppm);
        Vector2 desplaz = -(_vistaCentro - new Vector2(_centroMapa.x, _centroMapa.z)) * ppm;
        foreach (RectTransform capa in new[] { _fondoGrande, _encimaGrande })
        {
            capa.sizeDelta = tam;
            capa.anchoredPosition = desplaz;
        }

        // Los objetos: la cámara mira justo lo que se ve
        _camGrande.orthographicSize = _vistaMetros * 0.5f;
        _camGrande.transform.position = new Vector3(_vistaCentro.x, _alturaMax + 300f, _vistaCentro.y);

        Vector2 mitad = tam * 0.5f;
        _cocheGrande.anchoredPosition = Uv(_coche.position) * tam - mitad;
        _cocheGrande.localRotation = Quaternion.Euler(0f, 0f, -Rumbo());
        _baseGrande.rectTransform.anchoredPosition = Uv(_base) * tam - mitad;
        _marcaGrande.gameObject.SetActive(_hayMarca);
        if (_hayMarca) _marcaGrande.rectTransform.anchoredPosition = Uv(_marca) * tam - mitad;

        _rastroVistaGrande.Clear();
        foreach (Vector3 punto in _rastro)
            _rastroVistaGrande.Add(float.IsNaN(punto.x) ? new Vector2(float.NaN, float.NaN) : Uv(punto));
        _rastroVistaGrande.Add(Uv(_coche.position));
        _lineaGrande.SetVerticesDirty();
    }

    // Clic (sin arrastrar), A del mando o Intro: pone la marca (con el mando, en el centro). Repetir encima, X o Borrar: la quita
    private void LeerMarca()
    {
        Mouse raton = Mouse.current;
        Keyboard teclado = Keyboard.current;
        Gamepad mando = Gamepad.current;
        float ppm = _ladoMapaGrande / _vistaMetros;

        if (raton != null)
        {
            if (raton.leftButton.wasPressedThisFrame) _ratonAlPulsar = raton.position.ReadValue();
            if (raton.leftButton.wasReleasedThisFrame && (raton.position.ReadValue() - _ratonAlPulsar).magnitude < 6f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_marcoGrande, raton.position.ReadValue(), null, out Vector2 local) &&
                _marcoGrande.rect.Contains(local))
            {
                Vector2 mundo = _vistaCentro + local / ppm;
                ClicEnMapa(new Vector3(mundo.x, 0f, mundo.y), 22f / ppm);
            }
        }
        if ((mando != null && mando.buttonSouth.wasPressedThisFrame) || (teclado != null && teclado.enterKey.wasPressedThisFrame))
            ClicEnMapa(new Vector3(_vistaCentro.x, 0f, _vistaCentro.y), 22f / ppm);
        if ((mando != null && mando.buttonWest.wasPressedThisFrame) || (teclado != null && teclado.backspaceKey.wasPressedThisFrame))
            QuitarMarca();
    }

    private void ClicEnMapa(Vector3 punto, float cerca)
    {
        Vector3 d = punto - _marca;
        if (_hayMarca && new Vector2(d.x, d.z).magnitude < cerca) QuitarMarca();
        else PonerMarca(punto);
    }

    // Rueda del ratón, gatillos o Q/E para el zoom; arrastrar, stick izquierdo, WASD o flechas para moverse
    private void MoverVista(float dt)
    {
        Mouse raton = Mouse.current;
        Keyboard teclado = Keyboard.current;
        Gamepad mando = Gamepad.current;

        float zoom = 0f;
        Vector2 mover = Vector2.zero;

        if (raton != null)
        {
            zoom += raton.scroll.ReadValue().y * 0.0015f;
            if (raton.leftButton.isPressed)
            {
                float escala = _lienzoGrande != null ? _lienzoGrande.scaleFactor : 1f;
                mover -= raton.delta.ReadValue() * (_vistaMetros / (_ladoMapaGrande * escala));
            }
        }
        if (teclado != null)
        {
            if (teclado.eKey.isPressed || teclado.numpadPlusKey.isPressed) zoom += 2f * dt;
            if (teclado.qKey.isPressed || teclado.numpadMinusKey.isPressed) zoom -= 2f * dt;
            Vector2 dir = Vector2.zero;
            if (teclado.wKey.isPressed || teclado.upArrowKey.isPressed) dir.y += 1f;
            if (teclado.sKey.isPressed || teclado.downArrowKey.isPressed) dir.y -= 1f;
            if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed) dir.x += 1f;
            if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed) dir.x -= 1f;
            mover += dir * (_vistaMetros * 0.7f * dt);
        }
        if (mando != null)
        {
            zoom += (mando.rightTrigger.ReadValue() - mando.leftTrigger.ReadValue() + mando.rightStick.ReadValue().y) * 2f * dt;
            Vector2 stick = mando.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.02f) mover += stick * (_vistaMetros * 0.8f * dt);
        }

        _vistaMetros = Mathf.Clamp(_vistaMetros * Mathf.Exp(-zoom), Mathf.Min(_metrosMinimos, _ladoMundo), _ladoMundo);
        _vistaCentro += mover;

        float limite = (_ladoMundo - _vistaMetros) * 0.5f;
        _vistaCentro.x = Mathf.Clamp(_vistaCentro.x, _centroMapa.x - limite, _centroMapa.x + limite);
        _vistaCentro.y = Mathf.Clamp(_vistaCentro.y, _centroMapa.z - limite, _centroMapa.z + limite);
    }

    // ---------------------------------------------------------------- relieve del mapa grande

    // Arena lisa de pocos tonos: las alturas salen de la propia malla del terreno, sin la textura con grano
    private void GenerarRelieve(TerrenoArena terreno)
    {
        MeshFilter filtro = terreno.GetComponent<MeshFilter>();
        Mesh malla = filtro != null ? filtro.sharedMesh : null;
        if (malla == null || malla.vertexCount < 6) return;

        Vector3[] vertices = malla.vertices;
        Bounds b = malla.bounds;
        int celdas = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(vertices.Length / 6f)));
        int g = celdas + 1;
        float paso = b.size.x / celdas;
        float[] alt = new float[g * g];
        foreach (Vector3 v in vertices)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((v.x - b.min.x) / paso), 0, celdas);
            int iz = Mathf.Clamp(Mathf.RoundToInt((v.z - b.min.z) / paso), 0, celdas);
            alt[iz * g + ix] = v.y;
        }

        // Pendiente con vecinos a dos celdas: borra la ondulación fina de la arena
        float[] gx = new float[g * g], gz = new float[g * g];
        for (int z = 0; z < g; z++)
        {
            for (int x = 0; x < g; x++)
            {
                int x0 = Mathf.Max(x - 2, 0), x1 = Mathf.Min(x + 2, celdas);
                int z0 = Mathf.Max(z - 2, 0), z1 = Mathf.Min(z + 2, celdas);
                gx[z * g + x] = (alt[z * g + x1] - alt[z * g + x0]) / ((x1 - x0) * paso);
                gz[z * g + x] = (alt[z1 * g + x] - alt[z0 * g + x]) / ((z1 - z0) * paso);
            }
        }

        int n = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(b.size.x / Mathf.Max(0.1f, _metrosPorPixel))), 256, 2048);
        float[] h = new float[n * n];
        Color32[] pix = new Color32[n * n];

        float Muestra(float[] datos, float u, float w)
        {
            float fx = Mathf.Clamp(u * celdas, 0f, celdas), fz = Mathf.Clamp(w * celdas, 0f, celdas);
            int x0 = Mathf.Min((int)fx, celdas - 1), z0 = Mathf.Min((int)fz, celdas - 1);
            float tx = fx - x0, tz = fz - z0;
            float a = datos[z0 * g + x0] + (datos[z0 * g + x0 + 1] - datos[z0 * g + x0]) * tx;
            float c = datos[(z0 + 1) * g + x0] + (datos[(z0 + 1) * g + x0 + 1] - datos[(z0 + 1) * g + x0]) * tx;
            return a + (c - a) * tz;
        }

        Vector3 luz = new Vector3(-0.6f, 0.75f, 0.6f).normalized;   // del noroeste, como en los mapas de papel
        Color clara = _arenaClara, sombra = _arenaSombra;
        float exagerar = _exagerarRelieve;

        Parallel.For(0, n, z =>
        {
            float w = (z + 0.5f) / n;
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                h[z * n + x] = Muestra(alt, u, w);
                Vector3 normal = new Vector3(-Muestra(gx, u, w) * exagerar, 1f, -Muestra(gz, u, w) * exagerar).normalized;
                float sol = Mathf.Clamp01(Vector3.Dot(normal, luz) / luz.y);
                sol = Mathf.Round(Mathf.Lerp(0.2f, 1.05f, sol) * 5f) / 5f;
                Color col = Color.Lerp(sombra, clara, sol);
                pix[z * n + x] = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), 255);
            }
        });

        if (_curvasCada > 0f)
        {
            float cada = _curvasCada;
            Parallel.For(0, n - 1, z =>
            {
                for (int x = 0; x < n - 1; x++)
                {
                    int i = z * n + x;
                    int banda = Mathf.FloorToInt(h[i] / cada);
                    if (banda == Mathf.FloorToInt(h[i + 1] / cada) && banda == Mathf.FloorToInt(h[i + n] / cada)) continue;
                    Color32 c = pix[i];
                    pix[i] = new Color32((byte)(c.r * 0.92f), (byte)(c.g * 0.91f), (byte)(c.b * 0.90f), 255);
                }
            });
        }

        _relieve = new Texture2D(n, n, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
            hideFlags = HideFlags.DontSave
        };
        _relieve.SetPixels32(pix);
        _relieve.Apply(true, true);
    }

    // ---------------------------------------------------------------- construcción

    private Canvas Lienzo(string nombre, int orden)
    {
        GameObject objeto = new GameObject(nombre, typeof(Canvas), typeof(CanvasScaler));
        objeto.transform.SetParent(transform, false);
        Canvas canvas = objeto.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = orden;
        CanvasScaler escalador = objeto.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private void ConstruirMinimapa()
    {
        Canvas canvas = Lienzo("CanvasMinimapa", 5);
        _mini = canvas.gameObject;
        float d = _diametro;

        RectTransform raiz = Rect("Minimapa", canvas.transform);
        Fijar(raiz, Vector2.zero, Vector2.zero, new Vector2(_margen.x, _margen.y), new Vector2(d, d));
        _raizMini = raiz;
        _grupoMini = raiz.gameObject.AddComponent<CanvasGroup>();
        _grupoMini.alpha = _alfaSinRuta;

        // Sombra y un aro oscuro por fuera: contraste con la arena del juego
        Imagen("Sombra", raiz, new Color(0f, 0f, 0f, 0.3f), Sprites.Disco, new Vector2(d + 14f, d + 14f)).rectTransform.anchoredPosition = new Vector2(2f, -3f);

        // Recorte redondo: dentro, la imagen de la cámara y el rastro
        Image mascara = Imagen("Mascara", raiz, Color.white, Sprites.Disco, new Vector2(d, d));
        mascara.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        RawImage vista = RawImagen("Vista", mascara.transform, _rtMini);
        Estirar(vista.rectTransform);
        vista.color = new Color(_brilloVista, _brilloVista * 0.98f, _brilloVista * 0.96f);   // algo más oscuro que el juego
        _lineaMini = Linea("Rastro", mascara.transform, _rastroVistaMini, _grosorRastro);
        _rutaMini = Linea("Ruta", mascara.transform, _rutaVista, _grosorRastro + 1f);
        _rutaMini.color = _colorMarca;

        // Sombreado suave en el borde: hace de "lente" y separa el mapa del juego
        Imagen("Vineta", raiz, new Color(0f, 0f, 0f, 0.38f), Sprites.Vineta, new Vector2(d, d));
        Imagen("BordeOscuro", raiz, new Color(0.08f, 0.06f, 0.04f, 0.55f), Sprites.Anillo, new Vector2(d + 10f, d + 10f));

        _marcaMini = Imagen("Marca", raiz, _colorMarca, MarcasMapa.SpriteDe(IconoMapa.Hito), new Vector2(24f, 24f));
        ConSombra(_marcaMini.gameObject);

        _baseMini = Imagen("Base", raiz, Claro, MarcasMapa.SpriteDe(IconoMapa.Base), new Vector2(24f, 24f));
        ConSombra(_baseMini.gameObject);

        Imagen("Borde", raiz, new Color(Claro.r, Claro.g, Claro.b, 0.92f), Sprites.Anillo, new Vector2(d + 4f, d + 4f));

        Image coche = Imagen("Coche", raiz, Claro, Sprites.Flecha, new Vector2(18f, 22f));
        ConSombra(coche.gameObject);
        _cocheMini = coche.rectTransform;

        Image flecha = Imagen("FlechaBase", raiz, Claro, Sprites.Flecha, new Vector2(18f, 16f));
        ConSombra(flecha.gameObject);
        _flechaBase = flecha.rectTransform;
        Image casita = Imagen("Casita", _flechaBase, Claro, MarcasMapa.SpriteDe(IconoMapa.Base), new Vector2(18f, 18f));
        casita.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        ConSombra(casita.gameObject);
        _casita = casita.rectTransform;

        Image flechaMarca = Imagen("FlechaMarca", raiz, _colorMarca, Sprites.Flecha, new Vector2(20f, 18f));
        ConSombra(flechaMarca.gameObject);
        _flechaMarca = flechaMarca.rectTransform;

        _norte = UiMinima.CrearTexto("Norte", raiz, "n", 20, TextAnchor.MiddleCenter, Claro, UiMinima.Gruesa);
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Fijar(_norte.rectTransform, centro, centro, new Vector2(0f, d * 0.5f + 15f), new Vector2(30f, 26f));
    }

    private void ConstruirMapaGrande()
    {
        Canvas canvas = Lienzo("CanvasMapaGrande", 200);   // por encima de todo el HUD, brújula incluida
        _lienzoGrande = canvas;
        _grande = canvas.gameObject;
        float lado = _ladoMapaGrande;
        Vector2 centro = new Vector2(0.5f, 0.5f);

        Image velo = Imagen("Velo", canvas.transform, new Color(0.06f, 0.05f, 0.04f, 0.75f), null, Vector2.zero);
        Estirar(velo.rectTransform);
        velo.raycastTarget = true;

        Imagen("Sombra", canvas.transform, new Color(0f, 0f, 0f, 0.3f), null, new Vector2(lado + 12f, lado + 12f)).rectTransform.anchoredPosition = new Vector2(4f, -16f);

        // Ventana del mapa: recorta lo que se sale al hacer zoom
        RectTransform marco = Rect("Mapa", canvas.transform);
        Fijar(marco, centro, centro, new Vector2(0f, -10f), new Vector2(lado, lado));
        marco.gameObject.AddComponent<RectMask2D>();
        _marcoGrande = marco;

        // 1) Arena limpia (todo el terreno; se escala y se mueve con el zoom)
        _fondoGrande = Rect("Terreno", marco);
        Fijar(_fondoGrande, centro, centro, Vector2.zero, Vector2.one * lado);
        RawImage relieve = RawImagen("Relieve", _fondoGrande, _relieve);
        Estirar(relieve.rectTransform);
        if (_relieve == null) relieve.color = _arenaClara;

        // 2) Los objetos de verdad, con una sombra suave debajo (la misma foto, oscura y desplazada)
        _sombraObjetos = RawImagen("SombraObjetos", marco, _rtGrande);
        Estirar(_sombraObjetos.rectTransform);
        _sombraObjetos.color = new Color(0.12f, 0.08f, 0.04f, 0.45f);   // casi negra: silueta de sombra
        _sombraObjetos.rectTransform.anchoredPosition = new Vector2(4f, -5f);
        _objetos = RawImagen("Objetos", marco, _rtGrande);
        Estirar(_objetos.rectTransform);

        // 3) Encima: rastro, base y coche (se mueven con el terreno)
        _encimaGrande = Rect("Encima", marco);
        Fijar(_encimaGrande, centro, centro, Vector2.zero, Vector2.one * lado);
        // Lo que aún no has recorrido queda tapado por un velo de arena
        RawImage niebla = RawImagen("Niebla", _encimaGrande, _nieblaTex);
        Estirar(niebla.rectTransform);
        niebla.color = _colorNiebla;

        _lineaGrande = Linea("Rastro", _encimaGrande, _rastroVistaGrande, _grosorRastro * 1.3f);

        _baseGrande = Imagen("Base", _encimaGrande, Claro, MarcasMapa.SpriteDe(IconoMapa.Base), new Vector2(32f, 32f));
        ConSombra(_baseGrande.gameObject);

        _marcaGrande = Imagen("Marca", _encimaGrande, _colorMarca, MarcasMapa.SpriteDe(IconoMapa.Hito), new Vector2(34f, 34f));
        _marcaGrande.rectTransform.pivot = new Vector2(0.5f, 0.1f);   // la punta de la chincheta en el sitio
        ConSombra(_marcaGrande.gameObject);

        Image coche = Imagen("Coche", _encimaGrande, Claro, Sprites.Flecha, new Vector2(24f, 28f));
        ConSombra(coche.gameObject);
        _cocheGrande = coche.rectTransform;

        // Mira en el centro, para marcar con el mando
        Image mira = Imagen("Mira", marco, new Color(Claro.r, Claro.g, Claro.b, 0.5f), Sprites.Anillo, new Vector2(18f, 18f));
        mira.raycastTarget = false;

        Imagen("Borde", canvas.transform, new Color(Claro.r, Claro.g, Claro.b, 0.85f), Sprites.Marco, new Vector2(lado + 6f, lado + 6f))
            .rectTransform.anchoredPosition = new Vector2(0f, -10f);

        Text titulo = UiMinima.CrearTexto("Titulo", canvas.transform, "mapa", 34, TextAnchor.LowerLeft, Claro, UiMinima.Gruesa);
        Fijar(titulo.rectTransform, centro, new Vector2(0f, 0f), new Vector2(-lado * 0.5f, lado * 0.5f - 4f), new Vector2(300f, 44f));
        Text norte = UiMinima.CrearTexto("Norte", canvas.transform, "n", 24, TextAnchor.LowerRight, Claro, UiMinima.Gruesa);
        Fijar(norte.rectTransform, centro, new Vector2(1f, 0f), new Vector2(lado * 0.5f, lado * 0.5f - 4f), new Vector2(60f, 40f));
        Text ayuda = UiMinima.CrearTexto("Ayuda", canvas.transform,
            "rueda / gatillos · zoom     arrastrar / stick · mover     clic / a · marcar     " + _tecla.ToString().ToLower() + " / select · cerrar", 20,
            TextAnchor.UpperCenter, UiMinima.Tenue, UiMinima.Fina);
        Fijar(ayuda.rectTransform, centro, new Vector2(0.5f, 1f), new Vector2(0f, -lado * 0.5f - 26f), new Vector2(1300f, 30f));

        _grande.SetActive(false);
    }

    // ---------------------------------------------------------------- utilidades

    private LineaUI Linea(string nombre, Transform padre, List<Vector2> puntos, float grosor)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(CanvasRenderer), typeof(LineaUI));
        objeto.transform.SetParent(padre, false);
        LineaUI linea = objeto.GetComponent<LineaUI>();
        linea.Puntos = puntos;
        linea.Grosor = grosor;
        linea.color = _colorRastro;
        linea.raycastTarget = false;
        Estirar(linea.rectTransform);
        return linea;
    }

    private static RectTransform Rect(string nombre, Transform padre)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.transform.SetParent(padre, false);
        return (RectTransform)objeto.transform;
    }

    private static Image Imagen(string nombre, Transform padre, Color color, Sprite sprite, Vector2 tamano)
    {
        Image imagen = UiMinima.CrearImagen(nombre, padre, color, sprite);
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Fijar(imagen.rectTransform, centro, centro, Vector2.zero, tamano);
        return imagen;
    }

    private static RawImage RawImagen(string nombre, Transform padre, Texture textura)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(RawImage));
        objeto.transform.SetParent(padre, false);
        RawImage imagen = objeto.GetComponent<RawImage>();
        imagen.texture = textura;
        imagen.raycastTarget = false;
        return imagen;
    }

    private static void ConSombra(GameObject objeto)
    {
        Shadow sombra = objeto.AddComponent<Shadow>();
        sombra.effectColor = Sombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
    }

    private static void Fijar(RectTransform r, Vector2 ancla, Vector2 pivote, Vector2 posicion, Vector2 tamano)
    {
        r.anchorMin = ancla;
        r.anchorMax = ancla;
        r.pivot = pivote;
        r.anchoredPosition = posicion;
        r.sizeDelta = tamano;
    }

    private static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    // Disco, anillo fino, viñeta y flecha, dibujados por código con bordes suaves
    private static class Sprites
    {
        private static Sprite _disco, _anillo, _vineta, _flecha, _marco;

        // Borde cuadrado fino (3 px de 256)
        public static Sprite Marco => _marco != null ? _marco : (_marco = Crear(256, (x, y) =>
            Mathf.Min(Mathf.Min(x, 255f - x), Mathf.Min(y, 255f - y)) < 3f ? 1f : 0f));

        public static Sprite Disco => _disco != null ? _disco : (_disco = Crear(256, (x, y) => Mathf.Clamp01(127.5f - Dist(x, y) + 0.5f)));
        public static Sprite Anillo => _anillo != null ? _anillo : (_anillo = Crear(256, (x, y) =>
        {
            float d = Dist(x, y);
            return Mathf.Clamp01(127.5f - d + 0.5f) * Mathf.Clamp01(d - 123.5f + 0.5f);
        }));
        public static Sprite Vineta => _vineta != null ? _vineta : (_vineta = Crear(256, (x, y) =>
        {
            float d = Dist(x, y) / 128f;
            return Mathf.Clamp01(127.5f - Dist(x, y) + 0.5f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, d));
        }));
        public static Sprite Flecha => _flecha != null ? _flecha : (_flecha = Crear(64, Punta));

        private static float Dist(float x, float y) => Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f));

        private static float Punta(float x, float y)
        {
            int dentro = 0;
            for (int i = 0; i < 16; i++)
            {
                float px = x + (i % 4 + 0.5f) / 4f - 0.5f, py = y + (i / 4 + 0.5f) / 4f - 0.5f;
                float cx = Mathf.Abs(px - 31.5f);
                bool triangulo = py >= 4f && py <= 60f && cx <= (60f - py) * 0.5f;
                bool muesca = py < 22f && cx < (22f - py) * 1.1f;
                if (triangulo && !muesca) dentro++;
            }
            return dentro / 16f;
        }

        private static Sprite Crear(int n, System.Func<float, float, float> alfa)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color32[] pix = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pix[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alfa(x, y)) * 255f));
            tex.SetPixels32(pix);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
