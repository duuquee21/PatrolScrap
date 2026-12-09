using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Estilos de HUD de conducción. Se cambia en el Inspector o, jugando, con F3 / botón Select del mando.
public enum EstiloHud
{
    Completo,   // velocímetro grande + paneles de gasolina y maletero con casillas
    Compacto,   // una sola franja baja y centrada con todo lo importante
    Minimo,     // sin paneles: velocidad abajo a la derecha, líneas finas de gasolina/turbo, maletero en texto
    Discreto    // como Mínimo, pero gasolina, turbo y maletero solo aparecen cuando importan
}

// HUD de conducción de Patrol Scrap, todo creado por código. Sustituye a GasolinaUI e InventarioUI
// (el menú PatrolScrap > Configurar HUD de conducción hace el cambio).
//
// Arte propio (opcional): si existen estos sprites en Assets/Resources/UI_Conduccion/ se usan en lugar de los
// dibujados por código: Panel, Casilla, BarraMarco, Velocimetro, Aguja, IconoGasolina, IconoTurbo, IconoMaletero.
public class HudConduccion : MonoBehaviour
{
    [Header("Estilo")]
    [SerializeField] private EstiloHud _estilo = EstiloHud.Compacto;
    [SerializeField] private bool _recordarElegido = true;      // guarda el estilo elegido con F3 para la próxima vez
    [SerializeField] private Key _teclaCambiar = Key.F3;

    [Header("Datos (si se dejan vacíos, se buscan solos)")]
    [SerializeField] private Rigidbody _cuerpo;
    [SerializeField] private GasolinaCoche _gasolina;
    [SerializeField] private MotorCoche _motor;
    [SerializeField] private InventarioCoche _inventario;

    [Header("Velocímetro")]
    [SerializeField] private float _velocidadTopeKmh = 120f;      // velocidad a la que el arco llega al final
    [SerializeField] private float _multiplicadorVelocidad = 1f;  // para que se sienta más rápido: 1.5 = muestra un 50 % más
    [SerializeField] private float _tamanoDial = 330f;            // solo estilo Completo
    [SerializeField] private string _unidad = "KM/H";
    [SerializeField] private float _suavizado = 14f;

    [Header("Distribución")]
    [SerializeField] private Vector2 _margen = new Vector2(36f, 32f);

    [Header("Estilo Discreto")]
    [SerializeField] private float _segundosVisible = 3.5f;       // cuánto se queda un dato al cambiar
    [SerializeField] private float _umbralGasolina = 0.30f;       // por debajo, la gasolina se muestra siempre

    [Header("Colores")]
    [SerializeField] private Color _colorAmbar = new Color(0.95f, 0.62f, 0.18f);
    [SerializeField] private Color _colorCrema = new Color(0.96f, 0.90f, 0.78f);
    [SerializeField] private Color _colorVerde = new Color(0.55f, 0.78f, 0.35f);
    [SerializeField] private Color _colorRojo = new Color(0.92f, 0.27f, 0.18f);
    [SerializeField] private Color _colorTurbo = new Color(0.35f, 0.78f, 0.98f);
    [SerializeField] private Color _colorPista = new Color(0.22f, 0.18f, 0.15f, 1f);

    [Header("Maletero (estilo Completo)")]
    [SerializeField] private int _casillasPorFila = 5;
    [SerializeField] private float _fuerzaPulso = 0.25f;
    [SerializeField] private float _velocidadPulso = 4f;

    private const string CarpetaSprites = "UI_Conduccion/";
    private const string ClavePreferencia = "PatrolScrap.EstiloHud";

    private const float AnchoMaletero = 440f;
    private const float AltoCabecera = 84f;
    private const float TamanoCasilla = 72f;
    private const float Separacion = 6f;

    private class Casilla
    {
        public RectTransform Raiz;
        public Text Cantidad;
        public int Ultima;
        public float Pulso;
    }

    // Recursos
    private Font _fuente;
    private Sprite _spPanel, _spCasilla, _spBarraMarco, _spDial, _spAguja, _spIconoGas, _spIconoTurbo, _spIconoMaletero;

    // Lienzo actual
    private GameObject _lienzo;
    private Text _textoAviso;
    private float _avisoHasta;

    // Velocímetro
    private Image _arco;
    private RectTransform _aguja;
    private Text _textoVelocidad;
    private Text _textoTurbo;
    private float _kmhMostrado;

    // Gasolina y turbo
    private Image _rellenoGas;
    private Text _textoGasPorcentaje;
    private Image _rellenoTurbo;
    private string _prefijoGas = "";
    private int _decilGasolina = -1;

    // Maletero
    private RectTransform _panelMaletero;
    private RectTransform _contenedorCasillas;
    private Image _rellenoCarga;
    private Text _textoCarga;
    private string _prefijoCarga = "";
    private readonly Dictionary<MaterialChatarra, Casilla> _casillas = new Dictionary<MaterialChatarra, Casilla>();

    // Estilo Discreto
    private CanvasGroup _grupoVelocidad, _grupoGas, _grupoTurbo, _grupoCarga;
    private float _mostrarGasHasta, _mostrarCargaHasta;

    // ---------------------------------------------------------------- ciclo de vida

    private void Awake()
    {
        if (_recordarElegido && PlayerPrefs.HasKey(ClavePreferencia))
            _estilo = (EstiloHud)Mathf.Clamp(PlayerPrefs.GetInt(ClavePreferencia), 0, 3);

        BuscarReferencias();
        CargarRecursos();
        Construir();
    }

    private void OnEnable()
    {
        if (_inventario != null) _inventario.Cambiado += RefrescarMaletero;
    }

    private void OnDisable()
    {
        if (_inventario != null) _inventario.Cambiado -= RefrescarMaletero;
    }

    private void Start()
    {
        RefrescarMaletero();
        _mostrarGasHasta = Time.unscaledTime + _segundosVisible;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        LeerCambioEstilo();
        ActualizarVelocimetro(dt);
        ActualizarGasolina();
        AnimarPulsos(dt);
        ActualizarVisibilidad(dt);
        ActualizarAviso();
    }

    private void BuscarReferencias()
    {
        if (_motor == null) _motor = FindFirstObjectByType<MotorCoche>();
        if (_gasolina == null) _gasolina = FindFirstObjectByType<GasolinaCoche>();
        if (_inventario == null) _inventario = FindFirstObjectByType<InventarioCoche>();
        if (_cuerpo == null && _motor != null) _cuerpo = _motor.GetComponent<Rigidbody>();
    }

    private void CargarRecursos()
    {
        _fuente = Resources.Load<Font>("UI_Tienda/Fuentes/Anton-Regular");
        if (_fuente == null) _fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        _spPanel = Resources.Load<Sprite>(CarpetaSprites + "Panel");
        _spCasilla = Resources.Load<Sprite>(CarpetaSprites + "Casilla");
        _spBarraMarco = Resources.Load<Sprite>(CarpetaSprites + "BarraMarco");
        _spDial = Resources.Load<Sprite>(CarpetaSprites + "Velocimetro");
        _spAguja = Resources.Load<Sprite>(CarpetaSprites + "Aguja");
        _spIconoGas = Resources.Load<Sprite>(CarpetaSprites + "IconoGasolina");
        _spIconoTurbo = Resources.Load<Sprite>(CarpetaSprites + "IconoTurbo");
        _spIconoMaletero = Resources.Load<Sprite>(CarpetaSprites + "IconoMaletero");
    }

    // ---------------------------------------------------------------- cambio de estilo

    private void LeerCambioEstilo()
    {
        bool pulsado = false;

        Keyboard teclado = Keyboard.current;
        if (teclado != null && teclado[_teclaCambiar].wasPressedThisFrame) pulsado = true;

        Gamepad mando = Gamepad.current;
        if (mando != null && mando.selectButton.wasPressedThisFrame) pulsado = true;

        if (pulsado) PonerEstilo((EstiloHud)(((int)_estilo + 1) % 4), true);
    }

    public void PonerEstilo(EstiloHud estilo, bool avisar)
    {
        _estilo = estilo;
        if (_recordarElegido)
        {
            PlayerPrefs.SetInt(ClavePreferencia, (int)_estilo);
            PlayerPrefs.Save();
        }

        Construir();
        RefrescarMaletero();
        _mostrarGasHasta = Time.unscaledTime + _segundosVisible;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;

        if (avisar && _textoAviso != null)
        {
            _textoAviso.text = "HUD: " + _estilo.ToString().ToUpper() + "     [" + _teclaCambiar + "] PARA CAMBIAR";
            _avisoHasta = Time.unscaledTime + 2.2f;
        }
    }

    // ---------------------------------------------------------------- actualizar

    private void ActualizarVelocimetro(float dt)
    {
        float velocidad = 0f;
        if (_cuerpo != null)
        {
            Vector3 v = _cuerpo.linearVelocity;
            velocidad = new Vector3(v.x, 0f, v.z).magnitude;
        }

        float objetivo = velocidad * 3.6f * _multiplicadorVelocidad;
        _kmhMostrado = Mathf.Lerp(_kmhMostrado, objetivo, 1f - Mathf.Exp(-_suavizado * dt));
        float t = Mathf.Clamp01(_kmhMostrado / Mathf.Max(1f, _velocidadTopeKmh));

        bool turbo = _motor != null && _motor.TurboActivo;
        Color color = Color.Lerp(_colorAmbar, _colorRojo, Mathf.InverseLerp(0.6f, 1f, t));
        if (turbo) color = Color.Lerp(color, _colorTurbo, 0.65f);

        if (_arco != null)
        {
            _arco.fillAmount = 0.75f * t;
            _arco.color = color;
        }
        if (_aguja != null) _aguja.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * t);

        if (_textoVelocidad != null)
        {
            _textoVelocidad.text = Mathf.RoundToInt(_kmhMostrado).ToString();
            _textoVelocidad.color = turbo ? Color.Lerp(_colorCrema, _colorTurbo, 0.6f) : _colorCrema;
        }

        if (_textoTurbo != null)
        {
            Color apagado = new Color(_colorCrema.r, _colorCrema.g, _colorCrema.b, 0.25f);
            float latido = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 14f);
            _textoTurbo.color = turbo ? new Color(_colorTurbo.r * latido, _colorTurbo.g * latido, _colorTurbo.b * latido, 1f) : apagado;
        }
    }

    private void ActualizarGasolina()
    {
        if (_gasolina != null && _rellenoGas != null)
        {
            float nivel = _gasolina.Nivel01;
            _rellenoGas.rectTransform.anchorMax = new Vector2(nivel, 1f);

            Color color = nivel > 0.5f
                ? Color.Lerp(_colorAmbar, _colorVerde, (nivel - 0.5f) / 0.5f)
                : Color.Lerp(_colorRojo, _colorAmbar, nivel / 0.5f);

            bool reserva = _gasolina.EnReserva && _gasolina.TieneGasolina;
            if (reserva) color = Color.Lerp(color, Color.white, Mathf.PingPong(Time.unscaledTime * 4f, 1f) * 0.5f);
            _rellenoGas.color = color;

            if (_textoGasPorcentaje != null)
            {
                if (_gasolina.TieneGasolina)
                {
                    _textoGasPorcentaje.text = _prefijoGas + Mathf.CeilToInt(nivel * 100f) + "%";
                    _textoGasPorcentaje.color = reserva
                        ? Color.Lerp(_colorCrema, _colorRojo, Mathf.PingPong(Time.unscaledTime * 4f, 1f))
                        : _colorCrema;
                }
                else
                {
                    _textoGasPorcentaje.text = "SIN GAS";
                    _textoGasPorcentaje.color = _colorRojo;
                }
            }

            // Cada 10 % que baja, la gasolina reaparece un momento (estilo Discreto)
            int decil = Mathf.FloorToInt(nivel * 10f);
            if (_decilGasolina >= 0 && decil != _decilGasolina) _mostrarGasHasta = Time.unscaledTime + _segundosVisible;
            _decilGasolina = decil;
        }

        if (_rellenoTurbo != null && _motor != null)
        {
            _rellenoTurbo.rectTransform.anchorMax = new Vector2(_motor.DepositoTurbo01, 1f);
        }
    }

    // Solo el estilo Discreto oculta cosas: gasolina baja o cambio reciente, maletero lleno o cambio reciente, turbo en uso o recargando
    private void ActualizarVisibilidad(float dt)
    {
        bool auto = _estilo == EstiloHud.Discreto;
        float ahora = Time.unscaledTime;

        bool gasBaja = _gasolina != null && (!_gasolina.TieneGasolina || _gasolina.Nivel01 <= _umbralGasolina);
        bool lleno = _inventario != null && _inventario.Capacidad > 0 && _inventario.EspacioUsado >= _inventario.Capacidad;
        bool turboVisible = _motor != null && (_motor.TurboActivo || _motor.DepositoTurbo01 < 0.99f);

        Desvanecer(_grupoVelocidad, auto ? 0.85f : 1f, dt);
        Desvanecer(_grupoGas, !auto || gasBaja || ahora < _mostrarGasHasta ? 1f : 0f, dt);
        Desvanecer(_grupoCarga, !auto || lleno || ahora < _mostrarCargaHasta ? 1f : 0f, dt);
        Desvanecer(_grupoTurbo, !auto || turboVisible ? 1f : 0f, dt);
    }

    private static void Desvanecer(CanvasGroup grupo, float objetivo, float dt)
    {
        if (grupo == null) return;
        grupo.alpha = Mathf.MoveTowards(grupo.alpha, objetivo, dt * 3f);
    }

    private void ActualizarAviso()
    {
        if (_textoAviso == null) return;
        float a = Mathf.Clamp01((_avisoHasta - Time.unscaledTime) / 0.5f);
        Color c = _textoAviso.color;
        c.a = a;
        _textoAviso.color = c;
    }

    private void AnimarPulsos(float dt)
    {
        foreach (Casilla casilla in _casillas.Values)
        {
            if (casilla.Pulso <= 0f) continue;
            casilla.Pulso = Mathf.MoveTowards(casilla.Pulso, 0f, _velocidadPulso * dt);
            casilla.Raiz.localScale = Vector3.one * (1f + _fuerzaPulso * casilla.Pulso);
        }
    }

    private void RefrescarMaletero()
    {
        if (_inventario == null) return;

        float fraccion = _inventario.Capacidad > 0 ? (float)_inventario.EspacioUsado / _inventario.Capacidad : 0f;
        bool lleno = fraccion >= 1f;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;

        if (_rellenoCarga != null)
        {
            _rellenoCarga.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraccion), 1f);
            _rellenoCarga.color = lleno ? _colorRojo : _colorAmbar;
        }

        if (_textoCarga != null)
        {
            _textoCarga.text = _prefijoCarga + _inventario.EspacioUsado + " / " + _inventario.Capacidad
                               + (lleno && _estilo != EstiloHud.Compacto ? "  LLENO" : "");
            _textoCarga.color = lleno ? _colorRojo : _colorCrema;
        }

        if (_contenedorCasillas == null) return;

        int visibles = 0;
        foreach (KeyValuePair<MaterialChatarra, int> par in _inventario.Contenido)
        {
            if (!_casillas.TryGetValue(par.Key, out Casilla casilla))
            {
                casilla = CrearCasilla(par.Key);
                _casillas.Add(par.Key, casilla);
            }

            bool hay = par.Value > 0;
            casilla.Raiz.gameObject.SetActive(hay);
            if (hay) visibles++;

            casilla.Cantidad.text = "x" + par.Value;
            if (par.Value > casilla.Ultima) casilla.Pulso = 1f;
            casilla.Ultima = par.Value;
        }

        // El panel crece con las filas de casillas
        if (_panelMaletero != null)
        {
            int filas = Mathf.Max(1, Mathf.CeilToInt(visibles / (float)Mathf.Max(1, _casillasPorFila)));
            float alto = AltoCabecera + (visibles > 0 ? filas * (TamanoCasilla + Separacion) + 4f : 0f) + 18f;
            _panelMaletero.sizeDelta = new Vector2(_panelMaletero.sizeDelta.x, alto);
        }
    }

    // ---------------------------------------------------------------- construcción

    private void Construir()
    {
        if (_lienzo != null)
        {
            _lienzo.SetActive(false);
            Destroy(_lienzo);
        }

        // Todo lo del lienzo anterior queda huérfano
        _casillas.Clear();
        _arco = null; _aguja = null; _textoVelocidad = null; _textoTurbo = null;
        _rellenoGas = null; _textoGasPorcentaje = null; _rellenoTurbo = null;
        _panelMaletero = null; _contenedorCasillas = null; _rellenoCarga = null; _textoCarga = null;
        _grupoVelocidad = null; _grupoGas = null; _grupoTurbo = null; _grupoCarga = null;
        _prefijoGas = ""; _prefijoCarga = "";
        _decilGasolina = -1;

        _lienzo = new GameObject("CanvasHud", typeof(Canvas), typeof(CanvasScaler));
        _lienzo.transform.SetParent(transform, false);

        Canvas canvas = _lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler escalador = _lienzo.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        switch (_estilo)
        {
            case EstiloHud.Completo:
                ConstruirMaletero(_lienzo.transform);
                ConstruirGasolina(_lienzo.transform);
                ConstruirVelocimetro(_lienzo.transform);
                break;
            case EstiloHud.Compacto:
                ConstruirCompacto(_lienzo.transform);
                break;
            default:
                ConstruirMinimo(_lienzo.transform);
                break;
        }

        // Aviso al cambiar de estilo (arriba al centro)
        _textoAviso = CrearTexto("Aviso", _lienzo.transform, 26, TextAnchor.MiddleCenter, _colorAmbar);
        Fijar(_textoAviso.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 40f));
        Color transparente = _textoAviso.color;
        transparente.a = 0f;
        _textoAviso.color = transparente;
    }

    // ----- Compacto: una franja baja y centrada

    private void ConstruirCompacto(Transform padre)
    {
        const float ancho = 760f;
        const float alto = 96f;

        Image placa = CrearPlaca("Franja", padre, _spPanel);
        RectTransform raiz = placa.rectTransform;
        Fijar(raiz, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, _margen.y * 0.6f), new Vector2(ancho, alto));

        Vector2 arribaIzq = new Vector2(0f, 1f);
        Vector2 arribaDer = new Vector2(1f, 1f);
        Vector2 centro = new Vector2(0.5f, 0.5f);

        // Izquierda: gasolina y turbo
        Text etiquetaGas = CrearTexto("EtiquetaGas", raiz, 17, TextAnchor.MiddleLeft, _colorAmbar);
        etiquetaGas.text = "GASOLINA";
        Fijar(etiquetaGas.rectTransform, arribaIzq, arribaIzq, new Vector2(26f, -10f), new Vector2(120f, 22f));

        _textoGasPorcentaje = CrearTexto("PorcentajeGas", raiz, 20, TextAnchor.MiddleRight, _colorCrema);
        Fijar(_textoGasPorcentaje.rectTransform, arribaIzq, new Vector2(1f, 1f), new Vector2(262f, -10f), new Vector2(110f, 22f));

        _rellenoGas = CrearBarra("BarraGas", raiz, arribaIzq, new Vector2(26f, -35f), new Vector2(236f, 18f), 3f);

        if (_motor != null)
        {
            Text etiquetaTurbo = CrearTexto("EtiquetaTurbo", raiz, 14, TextAnchor.MiddleLeft, _colorTurbo);
            etiquetaTurbo.text = "TURBO";
            Fijar(etiquetaTurbo.rectTransform, arribaIzq, arribaIzq, new Vector2(26f, -59f), new Vector2(70f, 18f));

            _rellenoTurbo = CrearBarra("BarraTurbo", raiz, arribaIzq, new Vector2(88f, -61f), new Vector2(174f, 12f), 2f);
            _rellenoTurbo.color = _colorTurbo;
        }

        // Centro: velocidad
        _textoVelocidad = CrearTexto("Velocidad", raiz, 62, TextAnchor.MiddleCenter, _colorCrema);
        _textoVelocidad.text = "0";
        Fijar(_textoVelocidad.rectTransform, centro, centro, new Vector2(0f, 8f), new Vector2(190f, 72f));

        Text unidad = CrearTexto("Unidad", raiz, 17, TextAnchor.MiddleCenter, _colorAmbar);
        unidad.text = _unidad;
        Fijar(unidad.rectTransform, centro, centro, new Vector2(0f, -30f), new Vector2(120f, 22f));

        // Derecha: maletero
        Text etiquetaCarga = CrearTexto("EtiquetaCarga", raiz, 17, TextAnchor.MiddleLeft, _colorAmbar);
        etiquetaCarga.text = "MALETERO";
        Fijar(etiquetaCarga.rectTransform, arribaDer, new Vector2(0f, 1f), new Vector2(-262f, -10f), new Vector2(120f, 22f));

        _textoCarga = CrearTexto("Carga", raiz, 20, TextAnchor.MiddleRight, _colorCrema);
        Fijar(_textoCarga.rectTransform, arribaDer, arribaDer, new Vector2(-26f, -10f), new Vector2(110f, 22f));

        _rellenoCarga = CrearBarra("BarraCarga", raiz, arribaDer, new Vector2(-26f, -35f), new Vector2(236f, 18f), 3f);
    }

    // ----- Mínimo y Discreto: sin paneles, solo texto y líneas finas

    private void ConstruirMinimo(Transform padre)
    {
        bool discreto = _estilo == EstiloHud.Discreto;
        Vector2 abajoDer = new Vector2(1f, 0f);
        Vector2 abajoIzq = new Vector2(0f, 0f);
        Vector2 arribaIzq = new Vector2(0f, 1f);

        // Velocidad (abajo a la derecha)
        RectTransform contVel = CrearContenedor("Velocidad", padre);
        _grupoVelocidad = contVel.gameObject.AddComponent<CanvasGroup>();

        _textoVelocidad = CrearTexto("Velocidad", contVel, discreto ? 60 : 74, TextAnchor.LowerRight, _colorCrema);
        _textoVelocidad.text = "0";
        Fijar(_textoVelocidad.rectTransform, abajoDer, abajoDer, new Vector2(-_margen.x, 44f), new Vector2(300f, 96f));

        Text unidad = CrearTexto("Unidad", contVel, 22, TextAnchor.LowerRight, _colorAmbar);
        unidad.text = _unidad;
        Fijar(unidad.rectTransform, abajoDer, abajoDer, new Vector2(-_margen.x, 20f), new Vector2(300f, 28f));

        // Gasolina: línea fina en el borde de abajo y su texto
        RectTransform contGas = CrearContenedor("Gasolina", padre);
        _grupoGas = contGas.gameObject.AddComponent<CanvasGroup>();

        _rellenoGas = CrearLinea("LineaGas", contGas, 0f, 6f);

        _prefijoGas = "GASOLINA ";
        _textoGasPorcentaje = CrearTexto("PorcentajeGas", contGas, 22, TextAnchor.LowerLeft, _colorCrema);
        Fijar(_textoGasPorcentaje.rectTransform, abajoIzq, abajoIzq, new Vector2(_margen.x, 16f), new Vector2(340f, 28f));

        // Turbo: otra línea justo encima
        RectTransform contTurbo = CrearContenedor("Turbo", padre);
        _grupoTurbo = contTurbo.gameObject.AddComponent<CanvasGroup>();
        if (_motor != null)
        {
            _rellenoTurbo = CrearLinea("LineaTurbo", contTurbo, 9f, 4f);
            _rellenoTurbo.color = _colorTurbo;
        }

        // Maletero (arriba a la izquierda, solo texto)
        RectTransform contCarga = CrearContenedor("Maletero", padre);
        _grupoCarga = contCarga.gameObject.AddComponent<CanvasGroup>();

        _prefijoCarga = "MALETERO ";
        _textoCarga = CrearTexto("Carga", contCarga, 26, TextAnchor.UpperLeft, _colorCrema);
        Fijar(_textoCarga.rectTransform, arribaIzq, arribaIzq, new Vector2(_margen.x, -_margen.y), new Vector2(420f, 34f));

        if (discreto)
        {
            _grupoGas.alpha = 0f;
            _grupoTurbo.alpha = 0f;
            _grupoCarga.alpha = 0f;
        }
    }

    // Línea fina de ancho completo pegada abajo. Devuelve el relleno (se llena moviendo su anchorMax.x)
    private Image CrearLinea(string nombre, Transform padre, float y, float alto)
    {
        Image fondo = CrearImagen(nombre, padre, new Color(0f, 0f, 0f, 0.45f));
        RectTransform r = fondo.rectTransform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(1f, 0f);
        r.pivot = new Vector2(0.5f, 0f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(0f, alto);

        Image relleno = CrearImagen("Relleno", fondo.transform, _colorAmbar);
        relleno.sprite = HudSprites.Relleno;
        Estirar(relleno.rectTransform);
        return relleno;
    }

    // Rectángulo de pantalla completa para agrupar elementos (y poder desvanecerlos juntos)
    private RectTransform CrearContenedor(string nombre, Transform padre)
    {
        RectTransform r = CrearRect(nombre, padre);
        Estirar(r);
        return r;
    }

    // ----- Completo

    // Maletero (arriba a la izquierda)

    private void ConstruirMaletero(Transform padre)
    {
        Image placa = CrearPlaca("Maletero", padre, _spPanel);
        _panelMaletero = placa.rectTransform;
        Fijar(_panelMaletero, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(_margen.x, -_margen.y), new Vector2(AnchoMaletero, AltoCabecera + 18f));

        float x = 20f;
        if (_spIconoMaletero != null)
        {
            Image icono = CrearImagen("Icono", _panelMaletero, Color.white);
            icono.sprite = _spIconoMaletero;
            icono.preserveAspect = true;
            Fijar(icono.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(40f, 40f));
            x = 62f;
        }

        Text etiqueta = CrearTexto("Etiqueta", _panelMaletero, 24, TextAnchor.MiddleLeft, _colorAmbar);
        etiqueta.text = "MALETERO";
        Fijar(etiqueta.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -12f), new Vector2(240f, 34f));

        _textoCarga = CrearTexto("Carga", _panelMaletero, 28, TextAnchor.MiddleRight, _colorCrema);
        Fijar(_textoCarga.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -10f), new Vector2(200f, 38f));

        _rellenoCarga = CrearBarra("BarraCarga", _panelMaletero, new Vector2(0f, 1f), new Vector2(20f, -52f), new Vector2(AnchoMaletero - 40f, 22f), 3f);

        _contenedorCasillas = CrearRect("Casillas", _panelMaletero);
        Fijar(_contenedorCasillas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -(AltoCabecera - 2f)), new Vector2(AnchoMaletero - 40f, 160f));

        GridLayoutGroup rejilla = _contenedorCasillas.gameObject.AddComponent<GridLayoutGroup>();
        rejilla.cellSize = new Vector2(TamanoCasilla, TamanoCasilla);
        rejilla.spacing = new Vector2(Separacion, Separacion);
        rejilla.startCorner = GridLayoutGroup.Corner.UpperLeft;
        rejilla.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        rejilla.constraintCount = Mathf.Max(1, _casillasPorFila);
        rejilla.childAlignment = TextAnchor.UpperLeft;
    }

    private Casilla CrearCasilla(MaterialChatarra tipo)
    {
        Image marco = CrearPlaca("Casilla_" + tipo.Nombre, _contenedorCasillas, _spCasilla);
        marco.rectTransform.sizeDelta = new Vector2(TamanoCasilla, TamanoCasilla);

        // Muestra del color del material (o su icono), debajo del marco si hay arte propio
        Image muestra = CrearImagen("Color", marco.transform, tipo.Color);
        RectTransform rm = muestra.rectTransform;
        rm.anchorMin = Vector2.zero;
        rm.anchorMax = Vector2.one;
        rm.offsetMin = new Vector2(8f, 8f);
        rm.offsetMax = new Vector2(-8f, -8f);
        if (tipo.Icono != null)
        {
            Image icono = CrearImagen("Icono", muestra.transform, Color.white);
            icono.sprite = tipo.Icono;
            icono.preserveAspect = true;
            Estirar(icono.rectTransform);
        }

        Text nombre = CrearTexto("Nombre", marco.transform, 14, TextAnchor.UpperCenter, _colorCrema);
        nombre.text = tipo.Nombre.ToUpper();
        Fijar(nombre.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -9f), new Vector2(TamanoCasilla, 18f));

        Text cantidad = CrearTexto("Cantidad", marco.transform, 26, TextAnchor.LowerRight, Color.white);
        Fijar(cantidad.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-9f, 6f), new Vector2(TamanoCasilla, 30f));

        return new Casilla { Raiz = marco.rectTransform, Cantidad = cantidad };
    }

    // ----- Gasolina y turbo (abajo a la izquierda)

    private void ConstruirGasolina(Transform padre)
    {
        bool hayTurbo = _motor != null;
        float alto = hayTurbo ? 126f : 92f;

        Image placa = CrearPlaca("Gasolina", padre, _spPanel);
        Fijar(placa.rectTransform, Vector2.zero, Vector2.zero, _margen, new Vector2(520f, alto));
        RectTransform raiz = placa.rectTransform;

        float x = 20f;
        if (_spIconoGas != null)
        {
            Image icono = CrearImagen("Icono", raiz, Color.white);
            icono.sprite = _spIconoGas;
            icono.preserveAspect = true;
            Fijar(icono.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(40f, 40f));
            x = 62f;
        }

        Text etiqueta = CrearTexto("Etiqueta", raiz, 24, TextAnchor.MiddleLeft, _colorAmbar);
        etiqueta.text = "GASOLINA";
        Fijar(etiqueta.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -10f), new Vector2(240f, 34f));

        _textoGasPorcentaje = CrearTexto("Porcentaje", raiz, 30, TextAnchor.MiddleRight, _colorCrema);
        Fijar(_textoGasPorcentaje.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -8f), new Vector2(200f, 38f));

        _rellenoGas = CrearBarra("BarraGas", raiz, new Vector2(0f, 1f), new Vector2(20f, -50f), new Vector2(480f, 24f), 3f);

        if (hayTurbo)
        {
            Text turbo = CrearTexto("EtiquetaTurbo", raiz, 18, TextAnchor.MiddleLeft, _colorTurbo);
            turbo.text = "TURBO";
            Fijar(turbo.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(90f, 24f));

            _rellenoTurbo = CrearBarra("BarraTurbo", raiz, new Vector2(0f, 0f), new Vector2(112f, 17f), new Vector2(388f, 16f), 2f);
            _rellenoTurbo.color = _colorTurbo;
        }
    }

    // ----- Velocímetro (abajo a la derecha)

    private void ConstruirVelocimetro(Transform padre)
    {
        float d = _tamanoDial;
        RectTransform dial = CrearRect("Velocimetro", padre);
        Fijar(dial, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-_margen.x, _margen.y), new Vector2(d, d));

        Vector2 centro = new Vector2(0.5f, 0.5f);

        if (_spDial != null)
        {
            // Arte propio: el dial lleva su propia escala
            Image fondo = CrearImagen("Dial", dial, Color.white);
            fondo.sprite = _spDial;
            fondo.preserveAspect = true;
            Estirar(fondo.rectTransform);
        }
        else
        {
            Image borde = CrearImagen("Borde", dial, new Color(0.55f, 0.32f, 0.10f, 1f));
            borde.sprite = HudSprites.Disco;
            Fijar(borde.rectTransform, centro, centro, Vector2.zero, new Vector2(d, d));

            Image disco = CrearImagen("Disco", dial, new Color(0.07f, 0.06f, 0.06f, 0.94f));
            disco.sprite = HudSprites.Disco;
            Fijar(disco.rectTransform, centro, centro, Vector2.zero, new Vector2(d - 14f, d - 14f));
        }

        if (_spAguja != null)
        {
            // Aguja con arte propio: gira alrededor del centro del dial
            Image aguja = CrearImagen("Aguja", dial, Color.white);
            aguja.sprite = _spAguja;
            _aguja = aguja.rectTransform;
            Fijar(_aguja, centro, new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(d * 0.12f, d * 0.46f));
        }
        else
        {
            float lado = d * 0.88f;

            Image pista = CrearImagen("Pista", dial, _colorPista);
            ConfigurarArco(pista, lado);

            _arco = CrearImagen("Arco", dial, _colorAmbar);
            ConfigurarArco(_arco, lado);
        }

        if (_spDial == null) CrearMarcas(dial, d);

        _textoVelocidad = CrearTexto("Velocidad", dial, Mathf.RoundToInt(d * 0.31f), TextAnchor.MiddleCenter, _colorCrema);
        _textoVelocidad.text = "0";
        Fijar(_textoVelocidad.rectTransform, centro, centro, new Vector2(0f, d * 0.05f), new Vector2(d * 0.6f, d * 0.34f));

        Text unidad = CrearTexto("Unidad", dial, Mathf.RoundToInt(d * 0.075f), TextAnchor.MiddleCenter, _colorAmbar);
        unidad.text = _unidad;
        Fijar(unidad.rectTransform, centro, centro, new Vector2(0f, -d * 0.16f), new Vector2(d * 0.4f, d * 0.1f));

        if (_motor != null)
        {
            _textoTurbo = CrearTexto("Turbo", dial, Mathf.RoundToInt(d * 0.07f), TextAnchor.MiddleCenter, _colorTurbo);
            _textoTurbo.text = "TURBO";
            Fijar(_textoTurbo.rectTransform, centro, centro, new Vector2(0f, -d * 0.31f), new Vector2(d * 0.4f, d * 0.1f));
        }
    }

    // Arco de 270 grados: empieza abajo a la izquierda y termina abajo a la derecha
    private void ConfigurarArco(Image imagen, float lado)
    {
        imagen.sprite = HudSprites.Anillo;
        imagen.type = Image.Type.Filled;
        imagen.fillMethod = Image.FillMethod.Radial360;
        imagen.fillOrigin = (int)Image.Origin360.Bottom;
        imagen.fillClockwise = true;
        imagen.fillAmount = 0.75f;

        Vector2 centro = new Vector2(0.5f, 0.5f);
        Fijar(imagen.rectTransform, centro, centro, Vector2.zero, new Vector2(lado, lado));
        imagen.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
    }

    // 13 marcas con un número cada 3 (0, 30, 60, 90, 120 con el tope por defecto)
    private void CrearMarcas(RectTransform dial, float d)
    {
        float radioMarca = d * 0.88f * 0.5f * 0.80f;
        Vector2 centro = new Vector2(0.5f, 0.5f);

        for (int i = 0; i <= 12; i++)
        {
            bool mayor = i % 3 == 0;
            float angulo = 135f - 270f * (i / 12f);
            float rad = angulo * Mathf.Deg2Rad;
            Vector2 direccion = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));

            Color colorMarca = mayor ? _colorCrema : new Color(_colorCrema.r, _colorCrema.g, _colorCrema.b, 0.45f);
            Image marca = CrearImagen("Marca" + i, dial, colorMarca);
            Fijar(marca.rectTransform, centro, centro, direccion * radioMarca, new Vector2(mayor ? 5f : 3f, mayor ? 18f : 11f));
            marca.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angulo);

            if (mayor)
            {
                Text numero = CrearTexto("Numero" + i, dial, Mathf.RoundToInt(d * 0.05f), TextAnchor.MiddleCenter,
                    new Color(_colorCrema.r, _colorCrema.g, _colorCrema.b, 0.7f));
                numero.text = Mathf.RoundToInt(_velocidadTopeKmh * i / 12f).ToString();
                Fijar(numero.rectTransform, centro, centro, direccion * (radioMarca - 26f), new Vector2(60f, 24f));
            }
        }
    }

    // ---------------------------------------------------------------- utilidades de interfaz

    // Barra con marco: devuelve la imagen de relleno (se llena moviendo su anchorMax.x)
    private Image CrearBarra(string nombre, RectTransform padre, Vector2 ancla, Vector2 posicion, Vector2 tamano, float margen)
    {
        bool conArte = _spBarraMarco != null;

        Image fondo = CrearImagen(nombre, padre, conArte ? new Color(0.05f, 0.04f, 0.04f, 0.9f) : Color.white);
        if (!conArte)
        {
            fondo.sprite = HudSprites.BarraFondo;
            fondo.type = Image.Type.Sliced;
        }
        Fijar(fondo.rectTransform, ancla, ancla, posicion, tamano);

        RectTransform hueco = CrearRect("Hueco", fondo.transform);
        hueco.anchorMin = Vector2.zero;
        hueco.anchorMax = Vector2.one;
        hueco.offsetMin = new Vector2(margen, margen);
        hueco.offsetMax = new Vector2(-margen, -margen);

        Image relleno = CrearImagen("Relleno", hueco, _colorAmbar);
        relleno.sprite = HudSprites.Relleno;
        Estirar(relleno.rectTransform);

        // Con arte propio el marco se dibuja encima del relleno
        if (conArte)
        {
            Image marco = CrearImagen("Marco", fondo.transform, Color.white);
            marco.sprite = _spBarraMarco;
            marco.type = _spBarraMarco.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            Estirar(marco.rectTransform);
        }
        return relleno;
    }

    private Image CrearPlaca(string nombre, Transform padre, Sprite propio)
    {
        Image imagen = CrearImagen(nombre, padre, Color.white);
        Sprite sp = propio != null ? propio : HudSprites.Placa;
        imagen.sprite = sp;
        imagen.type = sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        return imagen;
    }

    private RectTransform CrearRect(string nombre, Transform padre)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.transform.SetParent(padre, false);
        return objeto.GetComponent<RectTransform>();
    }

    private Image CrearImagen(string nombre, Transform padre, Color color)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(padre, false);

        Image imagen = objeto.GetComponent<Image>();
        imagen.color = color;
        imagen.raycastTarget = false;
        return imagen;
    }

    private Text CrearTexto(string nombre, Transform padre, int tamano, TextAnchor alineacion, Color color)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Outline));
        objeto.transform.SetParent(padre, false);

        Text texto = objeto.GetComponent<Text>();
        texto.font = _fuente;
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.color = color;
        texto.raycastTarget = false;
        texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        texto.verticalOverflow = VerticalWrapMode.Overflow;   // Anton es alta: sin esto se esconden las líneas

        Outline contorno = objeto.GetComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.85f);
        contorno.effectDistance = new Vector2(2f, -2f);
        return texto;
    }

    private static void Fijar(RectTransform rect, Vector2 ancla, Vector2 pivote, Vector2 posicion, Vector2 tamano)
    {
        rect.anchorMin = ancla;
        rect.anchorMax = ancla;
        rect.pivot = pivote;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamano;
    }

    private static void Estirar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

// Sprites del HUD dibujados por código (placa con esquinas cortadas y remaches, marco de barra, discos y anillo).
// Se crean la primera vez que se piden.
public static class HudSprites
{
    private static Sprite _placa, _barraFondo, _relleno, _disco, _anillo;

    public static Sprite Placa { get { if (_placa == null) _placa = CrearPlaca(); return _placa; } }
    public static Sprite BarraFondo { get { if (_barraFondo == null) _barraFondo = CrearBarraFondo(); return _barraFondo; } }
    public static Sprite Relleno { get { if (_relleno == null) _relleno = CrearRelleno(); return _relleno; } }
    public static Sprite Disco { get { if (_disco == null) _disco = CrearAnillo(256, 0f); return _disco; } }
    public static Sprite Anillo { get { if (_anillo == null) _anillo = CrearAnillo(256, 0.17f); return _anillo; } }

    private static Texture2D Nueva(int ancho, int alto)
    {
        return new Texture2D(ancho, alto, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    private static float Grano(int x, int y)
    {
        unchecked
        {
            int h = x * 73856093 ^ y * 19349663;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h & 0xFFFF) / 65535f - 0.5f) * 0.03f;
        }
    }

    // Placa metálica oscura: borde negro, filo ámbar, esquinas cortadas y cuatro remaches
    private static Sprite CrearPlaca()
    {
        const int n = 48;
        Texture2D tex = Nueva(n, n);
        Color32[] px = new Color32[n * n];

        Color negro = new Color(0.04f, 0.03f, 0.03f, 1f);
        Color filo = new Color(0.62f, 0.37f, 0.12f, 1f);
        Color brillo = new Color(0.30f, 0.24f, 0.19f, 1f);
        Vector2[] remaches =
        {
            new Vector2(8f, 8f), new Vector2(n - 8f, 8f), new Vector2(8f, n - 8f), new Vector2(n - 8f, n - 8f)
        };

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Min(x, n - 1 - x);
                int dy = Mathf.Min(y, n - 1 - y);
                int borde = Mathf.Min(dx, dy);
                int esquina = dx + dy;

                Color c;
                if (esquina < 6) c = new Color(0f, 0f, 0f, 0f);
                else if (borde < 2 || esquina < 8) c = negro;
                else if (borde < 4 || esquina < 10) c = filo;
                else if (borde == 4 || esquina == 10) c = brillo;
                else
                {
                    float t = y / (float)(n - 1);
                    float g = Grano(x, y);
                    c = Color.Lerp(new Color(0.10f, 0.085f, 0.075f, 0.93f), new Color(0.19f, 0.16f, 0.14f, 0.93f), t);
                    c = new Color(c.r + g, c.g + g, c.b + g, c.a);
                }

                // Remaches: disco claro con sombra abajo a la derecha
                foreach (Vector2 r in remaches)
                {
                    float ddx = x + 0.5f - r.x;
                    float ddy = y + 0.5f - r.y;
                    float dist = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    if (dist < 2.6f)
                    {
                        bool sombra = ddx + (-ddy) > 1.2f;
                        c = sombra ? new Color(0.28f, 0.22f, 0.17f, 1f) : new Color(0.72f, 0.63f, 0.52f, 1f);
                    }
                }

                px[y * n + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(14, 14, 14, 14));
    }

    // Hueco de barra: fondo muy oscuro con filo ámbar apagado
    private static Sprite CrearBarraFondo()
    {
        const int n = 24;
        Texture2D tex = Nueva(n, n);
        Color32[] px = new Color32[n * n];

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Min(x, n - 1 - x);
                int dy = Mathf.Min(y, n - 1 - y);
                int borde = Mathf.Min(dx, dy);
                int esquina = dx + dy;

                Color c;
                if (esquina < 2) c = new Color(0f, 0f, 0f, 0f);
                else if (borde < 1 || esquina < 3) c = new Color(0.03f, 0.02f, 0.02f, 1f);
                else if (borde < 2 || esquina < 4) c = new Color(0.45f, 0.28f, 0.10f, 1f);
                else c = Color.Lerp(new Color(0.03f, 0.025f, 0.025f, 0.96f), new Color(0.09f, 0.075f, 0.065f, 0.96f), y / (float)(n - 1));

                px[y * n + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(6, 6, 6, 6));
    }

    // Relleno de barra: blanco con degradado vertical (se tiñe con Image.color)
    private static Sprite CrearRelleno()
    {
        const int alto = 16;
        Texture2D tex = Nueva(4, alto);
        Color32[] px = new Color32[4 * alto];

        for (int y = 0; y < alto; y++)
        {
            float t = y / (float)(alto - 1);
            float v = Mathf.Lerp(0.70f, 1f, t);
            if (y >= alto - 2) v = 1f;
            Color32 c = new Color32((byte)(v * 255f), (byte)(v * 255f), (byte)(v * 255f), 255);
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 4, alto), new Vector2(0.5f, 0.5f), 100f);
    }

    // Disco (grosor 0) o anillo (grosor = fracción del radio), con borde suave
    private static Sprite CrearAnillo(int n, float grosor)
    {
        Texture2D tex = Nueva(n, n);
        Color32[] px = new Color32[n * n];

        float centro = n * 0.5f;
        float radio = centro - 1f;
        float interior = grosor > 0f ? radio * (1f - grosor) : -1f;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - centro;
                float dy = y + 0.5f - centro;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float alfa = Mathf.Clamp01(radio - d + 0.5f);
                if (grosor > 0f) alfa *= Mathf.Clamp01(d - interior + 0.5f);

                px[y * n + x] = new Color32(255, 255, 255, (byte)(alfa * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
