using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Estilos de HUD de conducción. Se elige en el Inspector (Estilo Inicial) o, jugando, con F3 / botón Select del mando.
public enum EstiloHud
{
    Completo,   // velocímetro grande + paneles de gasolina y maletero con casillas
    Compacto,   // una sola franja baja y centrada con todo lo importante
    Minimo,     // sin paneles: velocidad abajo a la derecha, líneas finas de gasolina/turbo, maletero en texto
    Discreto,   // como Mínimo, pero gasolina, turbo y maletero solo aparecen cuando importan
    Colina      // estilo "over the hill": letra redondeada en minúsculas, brújula arriba, inclinómetros y maletero, gasolina bajo la velocidad
}

// HUD de conducción de Patrol Scrap, todo creado por código. Sustituye a GasolinaUI e InventarioUI
// (el menú PatrolScrap > Configurar HUD de conducción hace el cambio).
//
// Arte propio (opcional): si existen estos sprites en Assets/Resources/UI_Conduccion/ se usan en lugar de los
// dibujados por código: Panel, Casilla, BarraMarco, Velocimetro, Aguja, IconoGasolina, IconoTurbo, IconoMaletero.
[DefaultExecutionOrder(100)]   // después de CamaraSprung: si no, los avisos junto al coche irían un fotograma por detrás
public class HudConduccion : MonoBehaviour
{
    [Header("Estilo")]
    [SerializeField] private EstiloHud _estiloInicial = EstiloHud.Colina;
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
    private const string ClavePreferencia = "PatrolScrap.EstiloHud.v2";

    // Orden al pulsar F3
    private static readonly EstiloHud[] Ciclo =
    {
        EstiloHud.Colina, EstiloHud.Discreto, EstiloHud.Minimo, EstiloHud.Compacto, EstiloHud.Completo
    };

    [Header("Estilo Colina")]
    [SerializeField] private Color _colorClaro = new Color(0.98f, 0.96f, 0.92f);
    [SerializeField] private Color _colorSombra = new Color(0f, 0f, 0f, 0.35f);
    [SerializeField] private float _anguloAviso = 20f;      // a partir de aquí el inclinómetro se pone ámbar
    [SerializeField] private float _anguloPeligro = 32f;    // y aquí rojo: el coche está a punto de volcar
    [SerializeField] private bool _estilizarDinero = true;  // el dinero de arriba también pasa a este estilo

    [Header("Brújula (estilo Colina)")]
    [SerializeField] private float _anchoBrujula = 560f;
    [SerializeField, Range(60f, 360f)] private float _gradosBrujula = 180f;   // arco que se ve de lado a lado

    [Header("Avisos de material (+metal junto al coche)")]
    [SerializeField] private float _duracionAviso = 1.5f;       // s que se ve antes de desvanecerse
    [SerializeField] private float _separacionAviso = 2.4f;     // m a la derecha del centro del coche
    [SerializeField] private int _tamanoAviso = 30;

    private const int MaximoAvisos = 4;
    private const float EntradaAviso = 0.12f;   // s
    private const float SalidaAviso = 0.35f;    // s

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

    private class AvisoMaterial
    {
        public MaterialChatarra Tipo;
        public Text Texto;
        public int Cantidad;
        public float Nacido;
        public float Hasta;
        public float Pulso;
        public float Y;
    }

    private EstiloHud _estilo;

    // Recursos
    private Font _fuente;
    private Font _fuenteFina, _fuenteGruesa;   // Nunito, para el estilo Colina
    private Sprite _spPanel, _spCasilla, _spBarraMarco, _spDial, _spAguja, _spIconoGas, _spIconoTurbo, _spIconoMaletero;

    // Lienzo actual
    private GameObject _lienzo;
    private FilaIconos _filaAviso;
    private float _avisoHasta;

    // Velocímetro
    private Image _arco;
    private RectTransform _aguja;
    private Text _textoVelocidad;
    private Text _textoTurbo;
    private float _kmhMostrado;

    // Gasolina y turbo
    private Image _rellenoGas;
    private Image _iconoGas;       // solo si el icono es el dibujado por código: se tiñe como la línea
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

    // Avisos de material junto al coche
    private Camera _camara;
    private RectTransform _contenedorAvisos;
    private readonly List<AvisoMaterial> _avisos = new List<AvisoMaterial>();
    private readonly Dictionary<MaterialChatarra, int> _cantidadesVistas = new Dictionary<MaterialChatarra, int>();
    private bool _inventarioVisto;   // la primera lectura del maletero no genera avisos

    // Estilo Discreto
    private CanvasGroup _grupoVelocidad, _grupoGas, _grupoTurbo, _grupoCarga;
    private float _mostrarGasHasta, _mostrarCargaHasta;

    // Estilo Colina: brújula
    private class MarcaBrujula
    {
        public Graphic Grafico;   // letra (n, ne, e...) o rayita
        public float Angulo;      // grados desde el norte
        public float Alfa;        // opacidad en el centro de la cinta
    }

    private readonly List<MarcaBrujula> _marcasBrujula = new List<MarcaBrujula>();

    // Iconos de los sitios de interés (MarcasMapa) sobre la brújula
    private const float AnguloApuntado = 5f;   // grados: con un sitio así de centrado, debajo sale su distancia
    private const float AlturaIconos = -64f;
    private RectTransform _cintaBrujula;
    private readonly Dictionary<MarcaMapa, Image> _iconosBrujula = new Dictionary<MarcaMapa, Image>();

    // Avisos del mundo ("salto de 23 m"), encargos en curso y foto del mapa del tesoro
    private const float DuracionNota = 3.2f;
    private FilaIconos _filaNota;
    private float _notaHasta, _notaNacida;
    private object[] _nota = new object[0];
    private Color _colorNota = Color.white;
    private RectTransform _cajaEncargos;
    private readonly List<KeyValuePair<string, object[]>> _encargos = new List<KeyValuePair<string, object[]>>();
    private RectTransform _marcoFoto;
    private Texture2D _foto;
    private string _pieFoto;
    private float _fotoNacida;
    private float _rumbo;
    private int _rumboMostrado = -1;

    // Estilo Colina: inclinómetros
    private RectTransform _figuraCabeceo, _figuraAlabeo;
    private readonly List<Image> _piezasCabeceo = new List<Image>();
    private readonly List<Image> _piezasAlabeo = new List<Image>();

    // Estilo Colina: caja del maletero, que se llena y se cierra al completarse
    private const float AnguloTapa = 22f;
    private RectTransform _figuraMaletero, _tapaMaletero, _nivelMaletero;
    private readonly List<Image> _piezasMaletero = new List<Image>();
    private Text _textoMaletero;
    private float _nivelMostrado, _pulsoMaletero;
    private int _espacioAnterior;
    private Text _textoCabeceo, _textoAlabeo, _textoGradosRumbo;
    private float _cabeceo, _alabeo;
    private bool _minusculas;

    // ---------------------------------------------------------------- ciclo de vida

    private void Awake()
    {
        _estilo = _estiloInicial;
        if (_recordarElegido && PlayerPrefs.HasKey(ClavePreferencia))
            _estilo = (EstiloHud)Mathf.Clamp(PlayerPrefs.GetInt(ClavePreferencia), 0, Ciclo.Length - 1);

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
        EstilizarDinero();
        RefrescarMaletero();
        _mostrarGasHasta = Time.unscaledTime + _segundosVisible;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        LeerCambioEstilo();
        ActualizarVelocimetro(dt);
        ActualizarInclinacion(dt);
        ActualizarBrujula(dt);
        ActualizarCajaMaletero(dt);
        ActualizarGasolina();
        AnimarPulsos(dt);
        ActualizarVisibilidad(dt);
        ActualizarAviso();
        ActualizarNota();
        ActualizarFoto();
    }

    private void LateUpdate()
    {
        ActualizarAvisosMaterial(Time.unscaledDeltaTime);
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

        _fuenteFina = Resources.Load<Font>(CarpetaSprites + "Fuentes/Nunito-SemiBold");
        _fuenteGruesa = Resources.Load<Font>(CarpetaSprites + "Fuentes/Nunito-ExtraBold");
        if (_fuenteFina == null) _fuenteFina = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fuenteGruesa == null) _fuenteGruesa = _fuenteFina;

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
        // Select del mando abre el mapa (MapaGrande); el estilo se cambia con la tecla

        if (pulsado)
        {
            int i = System.Array.IndexOf(Ciclo, _estilo);
            PonerEstilo(Ciclo[(i + 1) % Ciclo.Length], true);
        }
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
        EstilizarDinero();
        RefrescarMaletero();
        _mostrarGasHasta = Time.unscaledTime + _segundosVisible;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;

        if (avisar && _filaAviso != null)
        {
            _filaAviso.Poner(Accion.EstiloHud, Txt(_estilo.ToString()));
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

            bool colina = _estilo == EstiloHud.Colina;
            bool reserva = _gasolina.EnReserva && _gasolina.TieneGasolina;

            // Colina: blanco como el resto del HUD, ámbar al bajar de la mitad y rojo en reserva
            if (colina)
                color = _gasolina.EnReserva ? _colorRojo : Color.Lerp(_colorAmbar, _colorClaro, Mathf.InverseLerp(0.2f, 0.5f, nivel));

            if (reserva) color = Color.Lerp(color, Color.white, Mathf.PingPong(Time.unscaledTime * 4f, 1f) * 0.5f);
            _rellenoGas.color = color;
            if (_iconoGas != null) _iconoGas.color = color;

            if (_textoGasPorcentaje != null)
            {
                if (_gasolina.TieneGasolina)
                {
                    // En Colina basta con la línea; la cifra solo sale en reserva
                    _textoGasPorcentaje.text = colina && !reserva ? "" : _prefijoGas + Mathf.CeilToInt(nivel * 100f) + "%";
                    _textoGasPorcentaje.color = reserva
                        ? Color.Lerp(_colorCrema, _colorRojo, Mathf.PingPong(Time.unscaledTime * 4f, 1f))
                        : _colorCrema;
                }
                else
                {
                    _textoGasPorcentaje.text = Txt("SIN GAS");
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

    // Discreto y Colina ocultan el turbo, salvo en uso o recargando.
    // El maletero y la gasolina solo se ocultan en Discreto (salvo lleno, baja o cambio reciente); en Colina se ven siempre.
    private void ActualizarVisibilidad(float dt)
    {
        bool auto = _estilo == EstiloHud.Discreto || _estilo == EstiloHud.Colina;
        float ahora = Time.unscaledTime;

        bool gasBaja = _gasolina != null && (!_gasolina.TieneGasolina || _gasolina.Nivel01 <= _umbralGasolina);
        bool lleno = _inventario != null && _inventario.Capacidad > 0 && _inventario.EspacioUsado >= _inventario.Capacidad;
        bool turboVisible = _motor != null && (_motor.TurboActivo || _motor.DepositoTurbo01 < 0.99f);

        Desvanecer(_grupoVelocidad, _estilo == EstiloHud.Discreto ? 0.85f : 1f, dt);
        Desvanecer(_grupoGas, _estilo != EstiloHud.Discreto || gasBaja || ahora < _mostrarGasHasta ? 1f : 0f, dt);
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
        if (_filaAviso == null) return;
        _filaAviso.Alfa = Mathf.Clamp01((_avisoHasta - Time.unscaledTime) / 0.5f);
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

        AvisarRecogidas();

        float fraccion = _inventario.Capacidad > 0 ? (float)_inventario.EspacioUsado / _inventario.Capacidad : 0f;
        bool lleno = fraccion >= 1f;
        _mostrarCargaHasta = Time.unscaledTime + _segundosVisible;

        if (_textoMaletero != null)
        {
            _textoMaletero.text = _inventario.EspacioUsado + "/" + _inventario.Capacidad;
            if (_inventario.EspacioUsado > _espacioAnterior) _pulsoMaletero = 1f;
        }
        _espacioAnterior = _inventario.EspacioUsado;

        if (_rellenoCarga != null)
        {
            _rellenoCarga.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraccion), 1f);
            _rellenoCarga.color = lleno ? _colorRojo : _colorAmbar;
        }

        if (_textoCarga != null)
        {
            _textoCarga.text = _prefijoCarga + _inventario.EspacioUsado + " / " + _inventario.Capacidad
                               + (lleno && _estilo != EstiloHud.Compacto ? Txt("  LLENO") : "");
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

    // ---------------------------------------------------------------- avisos de material

    // Compara el maletero con la última vez: solo avisa de lo que ha subido (descargar o perder piezas no avisa)
    private void AvisarRecogidas()
    {
        foreach (KeyValuePair<MaterialChatarra, int> par in _inventario.Contenido)
        {
            _cantidadesVistas.TryGetValue(par.Key, out int antes);
            _cantidadesVistas[par.Key] = par.Value;
            if (_inventarioVisto && par.Value > antes) MostrarAvisoMaterial(par.Key, par.Value - antes);
        }
        _inventarioVisto = true;
    }

    private void MostrarAvisoMaterial(MaterialChatarra tipo, int cantidad)
    {
        if (_contenedorAvisos == null) return;
        float ahora = Time.unscaledTime;

        // Si ese material ya está en pantalla, se suma en la misma línea
        AvisoMaterial aviso = _avisos.Find(a => a.Tipo == tipo);
        if (aviso != null)
        {
            aviso.Pulso = 1f;
        }
        else
        {
            if (_avisos.Count >= MaximoAvisos) QuitarAviso(0);

            Text texto = _minusculas
                ? CrearTextoSuave("Aviso_" + tipo.Nombre, _contenedorAvisos, _tamanoAviso, TextAnchor.MiddleLeft, _colorClaro, _fuenteGruesa)
                : CrearTexto("Aviso_" + tipo.Nombre, _contenedorAvisos, _tamanoAviso, TextAnchor.MiddleLeft, _colorCrema);
            Fijar(texto.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(240f, _tamanoAviso * 1.25f));

            aviso = new AvisoMaterial { Tipo = tipo, Texto = texto, Nacido = ahora };
            _avisos.Add(aviso);
            aviso.Y = AlturaAviso(_avisos.Count - 1);
        }

        aviso.Cantidad += cantidad;
        aviso.Hasta = ahora + _duracionAviso + SalidaAviso;
        aviso.Texto.text = Txt("+" + tipo.Nombre.ToUpper()) + (aviso.Cantidad > 1 ? " x" + aviso.Cantidad : "");
    }

    // Lista centrada en vertical a la altura del coche, con lo más nuevo abajo
    private float AlturaAviso(int indice)
    {
        return ((_avisos.Count - 1) * 0.5f - indice) * _tamanoAviso * 1.25f;
    }

    private void QuitarAviso(int indice)
    {
        Destroy(_avisos[indice].Texto.gameObject);
        _avisos.RemoveAt(indice);
    }

    private void ActualizarAvisosMaterial(float dt)
    {
        if (_contenedorAvisos == null || _avisos.Count == 0) return;
        float ahora = Time.unscaledTime;

        for (int i = _avisos.Count - 1; i >= 0; i--)
        {
            if (ahora >= _avisos[i].Hasta) QuitarAviso(i);
        }

        bool visible = ColocarJuntoAlCoche();
        float k = 1f - Mathf.Exp(-14f * dt);

        for (int i = 0; i < _avisos.Count; i++)
        {
            AvisoMaterial aviso = _avisos[i];
            float entrada = Mathf.Clamp01((ahora - aviso.Nacido) / EntradaAviso);
            float salida = Mathf.Clamp01((aviso.Hasta - ahora) / SalidaAviso);

            aviso.Y = Mathf.Lerp(aviso.Y, AlturaAviso(i), k);
            aviso.Pulso = Mathf.MoveTowards(aviso.Pulso, 0f, 5f * dt);

            RectTransform r = aviso.Texto.rectTransform;
            r.anchoredPosition = new Vector2(-14f * (1f - entrada), aviso.Y);
            r.localScale = Vector3.one * (1f + 0.15f * aviso.Pulso);

            Color c = aviso.Texto.color;
            c.a = visible ? Mathf.Min(entrada, salida) : 0f;
            aviso.Texto.color = c;
        }
    }

    // Lleva el contenedor al lado derecho del coche. Devuelve false si el coche no está delante de la cámara
    private bool ColocarJuntoAlCoche()
    {
        if (_camara == null) _camara = Camera.main;
        Transform coche = _cuerpo != null ? _cuerpo.transform : (_motor != null ? _motor.transform : null);
        if (_camara == null || coche == null) return false;

        Vector3 pantalla = _camara.WorldToScreenPoint(coche.position + _camara.transform.right * _separacionAviso);
        if (pantalla.z <= 0f) return false;

        RectTransform lienzo = (RectTransform)_lienzo.transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(lienzo, pantalla, null, out Vector2 local)) return false;

        _contenedorAvisos.anchoredPosition = local;
        return true;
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
        _avisos.Clear();
        _contenedorAvisos = null;
        _arco = null; _aguja = null; _textoVelocidad = null; _textoTurbo = null;
        _rellenoGas = null; _iconoGas = null; _textoGasPorcentaje = null; _rellenoTurbo = null;
        _panelMaletero = null; _contenedorCasillas = null; _rellenoCarga = null; _textoCarga = null;
        _grupoVelocidad = null; _grupoGas = null; _grupoTurbo = null; _grupoCarga = null;
        _prefijoGas = ""; _prefijoCarga = "";
        _decilGasolina = -1;
        _figuraCabeceo = null; _figuraAlabeo = null;
        _piezasCabeceo.Clear(); _piezasAlabeo.Clear();
        _figuraMaletero = null; _tapaMaletero = null; _nivelMaletero = null; _textoMaletero = null;
        _piezasMaletero.Clear();
        _textoCabeceo = null; _textoAlabeo = null; _textoGradosRumbo = null;
        _marcasBrujula.Clear();
        _iconosBrujula.Clear();
        _cintaBrujula = null;
        _filaNota = null; _cajaEncargos = null; _marcoFoto = null;
        _rumboMostrado = -1;
        _minusculas = _estilo == EstiloHud.Colina;

        _lienzo = new GameObject("CanvasHud", typeof(Canvas), typeof(CanvasScaler));
        _lienzo.transform.SetParent(transform, false);

        Canvas canvas = _lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler escalador = _lienzo.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        // Avisos de material: lo primero, para que queden por debajo del resto del HUD
        _contenedorAvisos = CrearRect("AvisosMaterial", _lienzo.transform);
        Fijar(_contenedorAvisos, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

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
            case EstiloHud.Colina:
                ConstruirColina(_lienzo.transform);
                break;
            default:
                ConstruirMinimo(_lienzo.transform);
                break;
        }

        ConstruirNotas(_lienzo.transform);

        // Aviso al cambiar de estilo (arriba al centro)
        _filaAviso = FilaIconos.Crear("Aviso", _lienzo.transform, 30, TextAnchor.MiddleCenter,
                                      _minusculas ? _colorClaro : _colorAmbar, _minusculas ? _fuenteFina : _fuenteGruesa);
        _filaAviso.Colocar(new Vector2(0.5f, 1f), new Vector2(0f, _estilo == EstiloHud.Colina ? -190f : -90f));   // en Colina, bajo la brújula
        _filaAviso.Alfa = 0f;
    }

    // ----- Colina: inspirado en "over the hill". Sin paneles, minúsculas, letra redondeada y sombra suave.
    //   arriba centro:   brújula de cinta con los grados del rumbo
    //   abajo izquierda: inclinómetros (coche de lado y por detrás) y maletero (caja que se llena)
    //   abajo derecha:   velocidad y, debajo, gasolina (icono y línea, siempre) y turbo (solo en uso o recargando)

    private void ConstruirColina(Transform padre)
    {
        Vector2 abajoDer = new Vector2(1f, 0f);
        float mx = _margen.x + 12f;
        float my = _margen.y + 4f;

        ConstruirBrujula(padre);

        // Inclinómetros y maletero
        RectTransform instrumentos = CrearContenedor("Instrumentos", padre);
        _figuraCabeceo = CrearInclinometro("Cabeceo", instrumentos, new Vector2(mx, my), true, _piezasCabeceo, out _textoCabeceo);
        _figuraAlabeo = CrearInclinometro("Alabeo", instrumentos, new Vector2(mx + 104f, my), false, _piezasAlabeo, out _textoAlabeo);
        CrearCajaMaletero(instrumentos, new Vector2(mx + 208f, my));

        // Velocidad
        RectTransform contVel = CrearContenedor("Velocidad", padre);
        _grupoVelocidad = contVel.gameObject.AddComponent<CanvasGroup>();

        _textoVelocidad = CrearTextoSuave("Velocidad", contVel, 64, TextAnchor.LowerRight, _colorClaro, _fuenteGruesa);
        _textoVelocidad.text = "0";
        Fijar(_textoVelocidad.rectTransform, abajoDer, abajoDer, new Vector2(-mx - 66f, my + 18f), new Vector2(240f, 80f));

        Text unidad = CrearTextoSuave("Unidad", contVel, 22, TextAnchor.LowerLeft, Atenuado(_colorClaro, 0.75f), _fuenteFina);
        unidad.text = _unidad.ToLower();
        Fijar(unidad.rectTransform, abajoDer, abajoDer, new Vector2(-mx, my + 28f), new Vector2(62f, 30f));

        // Gasolina: línea bajo la velocidad, con el surtidor apoyado en su extremo izquierdo
        const float anchoLinea = 280f;
        RectTransform contGas = CrearContenedor("Gasolina", padre);
        _grupoGas = contGas.gameObject.AddComponent<CanvasGroup>();
        _rellenoGas = CrearLineaCorta("LineaGas", contGas, new Vector2(-mx, my + 6f), new Vector2(anchoLinea, 5f));

        Image surtidor = CrearImagen("IconoGas", contGas, _spIconoGas != null ? Color.white : _colorClaro);
        surtidor.sprite = _spIconoGas != null ? _spIconoGas : HudSprites.Surtidor;
        surtidor.preserveAspect = true;
        Fijar(surtidor.rectTransform, abajoDer, Vector2.zero, new Vector2(-mx - anchoLinea, my + 17f), new Vector2(28f, 28f));
        Shadow sombraSurtidor = surtidor.gameObject.AddComponent<Shadow>();
        sombraSurtidor.effectColor = _colorSombra;
        sombraSurtidor.effectDistance = new Vector2(1.5f, -2f);
        if (_spIconoGas == null) _iconoGas = surtidor;

        // Cifra junto al icono: solo en reserva o sin gasolina
        _textoGasPorcentaje = CrearTextoSuave("PorcentajeGas", contGas, 18, TextAnchor.MiddleLeft, _colorClaro, _fuenteFina);
        Fijar(_textoGasPorcentaje.rectTransform, abajoDer, Vector2.zero, new Vector2(-mx - anchoLinea + 34f, my + 18f), new Vector2(70f, 24f));

        // Turbo: otra línea, más fina, justo debajo
        RectTransform contTurbo = CrearContenedor("Turbo", padre);
        _grupoTurbo = contTurbo.gameObject.AddComponent<CanvasGroup>();
        if (_motor != null)
        {
            _rellenoTurbo = CrearLineaCorta("LineaTurbo", contTurbo, new Vector2(-mx, my - 2f), new Vector2(anchoLinea, 3f));
            _rellenoTurbo.color = _colorTurbo;
        }

        _grupoGas.alpha = 0f;
        _grupoTurbo.alpha = 0f;
    }

    // Caja abierta con su tapa, del mismo tamaño y formato que los inclinómetros. Debajo, lo que llevas y lo que cabe
    private void CrearCajaMaletero(Transform padre, Vector2 posicion)
    {
        Vector2 abajoCentro = new Vector2(0.5f, 0f);
        Vector2 centro = new Vector2(0.5f, 0.5f);

        RectTransform caja = CrearRect("Maletero", padre);
        Fijar(caja, Vector2.zero, Vector2.zero, posicion, new Vector2(92f, 92f));

        _figuraMaletero = CrearRect("Figura", caja);
        Fijar(_figuraMaletero, abajoCentro, centro, new Vector2(0f, 56f), new Vector2(64f, 44f));

        // Fondo y paredes
        Pieza(_figuraMaletero, _piezasMaletero, new Vector2(0f, -13f), new Vector2(46f, 4f), null);
        Pieza(_figuraMaletero, _piezasMaletero, new Vector2(-21f, -1f), new Vector2(4f, 20f), null);
        Pieza(_figuraMaletero, _piezasMaletero, new Vector2(21f, -1f), new Vector2(4f, 20f), null);

        // Tapa: gira sobre la esquina de arriba a la izquierda
        Pieza(_figuraMaletero, _piezasMaletero, Vector2.zero, new Vector2(46f, 4f), null);
        _tapaMaletero = _piezasMaletero[_piezasMaletero.Count - 1].rectTransform;
        _tapaMaletero.pivot = new Vector2(0f, 0.5f);
        _tapaMaletero.anchoredPosition = new Vector2(-23f, 13f);

        // Carga: sube desde el fondo moviendo su anchorMax.y
        RectTransform hueco = CrearRect("Hueco", _figuraMaletero);
        Fijar(hueco, centro, centro, new Vector2(0f, -0.5f), new Vector2(34f, 17f));
        Image nivel = CrearImagen("Nivel", hueco, _colorClaro);
        _nivelMaletero = nivel.rectTransform;
        Estirar(_nivelMaletero);
        _piezasMaletero.Add(nivel);

        _textoMaletero = CrearTextoSuave("Capacidad", caja, 20, TextAnchor.LowerCenter, Atenuado(_colorClaro, 0.75f), _fuenteFina);
        Fijar(_textoMaletero.rectTransform, abajoCentro, abajoCentro, Vector2.zero, new Vector2(92f, 26f));
    }

    private void ActualizarCajaMaletero(float dt)
    {
        if (_figuraMaletero == null || _inventario == null) return;

        float fraccion = _inventario.Capacidad > 0 ? Mathf.Clamp01((float)_inventario.EspacioUsado / _inventario.Capacidad) : 0f;
        bool lleno = fraccion >= 1f;
        float k = 1f - Mathf.Exp(-10f * dt);

        _nivelMostrado = Mathf.Lerp(_nivelMostrado, fraccion, k);
        _nivelMaletero.anchorMax = new Vector2(1f, _nivelMostrado);
        _tapaMaletero.localRotation = Quaternion.Slerp(_tapaMaletero.localRotation, Quaternion.Euler(0f, 0f, lleno ? 0f : AnguloTapa), k);

        _pulsoMaletero = Mathf.MoveTowards(_pulsoMaletero, 0f, _velocidadPulso * dt);
        _figuraMaletero.localScale = Vector3.one * (1f + 0.18f * _pulsoMaletero);

        // Mismos avisos que los inclinómetros: ámbar cuando queda poco sitio, rojo si no cabe nada más
        Color color = _colorClaro;
        if (lleno) color = Color.Lerp(_colorRojo, _colorClaro, Mathf.PingPong(Time.unscaledTime * 3f, 0.5f));
        else if (fraccion >= 0.8f) color = _colorAmbar;

        foreach (Image pieza in _piezasMaletero) pieza.color = color;
        _textoMaletero.color = fraccion >= 0.8f ? color : Atenuado(_colorClaro, 0.75f);
    }

    // Silueta del coche (de lado o por detrás) que gira con la inclinación, dos marcas de nivel fijas y los grados debajo
    private RectTransform CrearInclinometro(string nombre, Transform padre, Vector2 posicion, bool lateral,
                                            List<Image> piezas, out Text grados)
    {
        Vector2 abajoCentro = new Vector2(0.5f, 0f);
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Color marca = Atenuado(_colorClaro, 0.45f);

        RectTransform caja = CrearRect(nombre, padre);
        Fijar(caja, Vector2.zero, Vector2.zero, posicion, new Vector2(92f, 92f));

        Image izquierda = CrearImagen("NivelIzq", caja, marca);
        Fijar(izquierda.rectTransform, abajoCentro, centro, new Vector2(-40f, 56f), new Vector2(12f, 2f));
        Image derecha = CrearImagen("NivelDer", caja, marca);
        Fijar(derecha.rectTransform, abajoCentro, centro, new Vector2(40f, 56f), new Vector2(12f, 2f));

        RectTransform figura = CrearRect("Figura", caja);
        Fijar(figura, abajoCentro, centro, new Vector2(0f, 56f), new Vector2(64f, 44f));

        if (lateral)
        {
            // Morro hacia la derecha: carrocería, cabina atrasada, dos ruedas
            Pieza(figura, piezas, new Vector2(0f, 2f), new Vector2(54f, 13f), null);
            Pieza(figura, piezas, new Vector2(-7f, 14f), new Vector2(24f, 12f), null);
            Pieza(figura, piezas, new Vector2(-17f, -8f), new Vector2(14f, 14f), HudSprites.Disco);
            Pieza(figura, piezas, new Vector2(17f, -8f), new Vector2(14f, 14f), HudSprites.Disco);
        }
        else
        {
            // Visto por detrás: carrocería, cabina y dos ruedas a los lados
            Pieza(figura, piezas, new Vector2(0f, 2f), new Vector2(40f, 14f), null);
            Pieza(figura, piezas, new Vector2(0f, 15f), new Vector2(28f, 12f), null);
            Pieza(figura, piezas, new Vector2(-17f, -8f), new Vector2(9f, 14f), null);
            Pieza(figura, piezas, new Vector2(17f, -8f), new Vector2(9f, 14f), null);
        }

        grados = CrearTextoSuave("Grados", caja, 20, TextAnchor.LowerCenter, Atenuado(_colorClaro, 0.75f), _fuenteFina);
        Fijar(grados.rectTransform, abajoCentro, abajoCentro, Vector2.zero, new Vector2(92f, 26f));
        grados.text = "0°";
        return figura;
    }

    private void Pieza(RectTransform figura, List<Image> piezas, Vector2 posicion, Vector2 tamano, Sprite sprite)
    {
        Image pieza = CrearImagen("Pieza", figura, _colorClaro);
        if (sprite != null) pieza.sprite = sprite;
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Fijar(pieza.rectTransform, centro, centro, posicion, tamano);

        Shadow sombra = pieza.gameObject.AddComponent<Shadow>();
        sombra.effectColor = _colorSombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
        piezas.Add(pieza);
    }

    // Línea fina anclada abajo a la derecha. Devuelve el relleno (se llena moviendo su anchorMax.x)
    private Image CrearLineaCorta(string nombre, Transform padre, Vector2 posicion, Vector2 tamano)
    {
        Image fondo = CrearImagen(nombre, padre, new Color(1f, 1f, 1f, 0.18f));
        Fijar(fondo.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), posicion, tamano);

        Image relleno = CrearImagen("Relleno", fondo.transform, _colorClaro);
        Estirar(relleno.rectTransform);
        return relleno;
    }

    private void ActualizarInclinacion(float dt)
    {
        if (_figuraCabeceo == null) return;

        Transform coche = _cuerpo != null ? _cuerpo.transform : (_motor != null ? _motor.transform : null);
        if (coche == null) return;

        Vector3 delante = coche.forward;
        Vector3 derecha = coche.right;

        float cabeceo = Mathf.Asin(Mathf.Clamp(delante.y, -1f, 1f)) * Mathf.Rad2Deg;   // + = morro arriba
        float alabeo = Mathf.Asin(Mathf.Clamp(derecha.y, -1f, 1f)) * Mathf.Rad2Deg;    // + = lado derecho arriba
        float k = 1f - Mathf.Exp(-10f * dt);
        _cabeceo = Mathf.Lerp(_cabeceo, cabeceo, k);
        _alabeo = Mathf.Lerp(_alabeo, alabeo, k);

        _figuraCabeceo.localRotation = Quaternion.Euler(0f, 0f, _cabeceo);
        _figuraAlabeo.localRotation = Quaternion.Euler(0f, 0f, _alabeo);

        _textoCabeceo.text = Mathf.RoundToInt(Mathf.Abs(_cabeceo)) + "°";
        _textoAlabeo.text = Mathf.RoundToInt(Mathf.Abs(_alabeo)) + "°";
        Tenir(_piezasCabeceo, _textoCabeceo, Mathf.Abs(_cabeceo));
        Tenir(_piezasAlabeo, _textoAlabeo, Mathf.Abs(_alabeo));
    }

    // Cinta horizontal arriba en el centro: una marca cada 15°, letra cada 45°, y debajo los grados exactos
    private void ConstruirBrujula(Transform padre)
    {
        Vector2 arribaCentro = new Vector2(0.5f, 1f);
        Vector2 centro = new Vector2(0.5f, 0.5f);

        RectTransform cinta = CrearRect("Brujula", padre);
        Fijar(cinta, arribaCentro, arribaCentro, new Vector2(0f, -24f), new Vector2(_anchoBrujula, 80f));
        _cintaBrujula = cinta;

        for (int angulo = 0; angulo < 360; angulo += 15)
        {
            Graphic grafico;
            float alfa;

            if (angulo % 45 == 0)
            {
                bool principal = angulo % 90 == 0;   // n, e, s, o
                Text letra = CrearTextoSuave("Letra" + angulo, cinta, principal ? 32 : 20, TextAnchor.MiddleCenter,
                                             _colorClaro, principal ? _fuenteGruesa : _fuenteFina);
                letra.text = Cardinales[angulo / 45];
                Fijar(letra.rectTransform, arribaCentro, centro, new Vector2(0f, -32f), new Vector2(50f, 40f));
                grafico = letra;
                alfa = principal ? 1f : 0.8f;
            }
            else
            {
                Image raya = CrearImagen("Raya" + angulo, cinta, _colorClaro);
                Fijar(raya.rectTransform, arribaCentro, centro, new Vector2(0f, -32f), new Vector2(2f, 10f));
                grafico = raya;
                alfa = 0.5f;
            }

            _marcasBrujula.Add(new MarcaBrujula { Grafico = grafico, Angulo = angulo, Alfa = alfa });
        }

        // Marca fija del centro: hacia dónde apunta el morro
        Image indicador = CrearImagen("Indicador", cinta, _colorAmbar);
        Fijar(indicador.rectTransform, arribaCentro, arribaCentro, Vector2.zero, new Vector2(3f, 10f));

        _textoGradosRumbo = CrearTextoSuave("GradosRumbo", cinta, 20, TextAnchor.MiddleCenter, Atenuado(_colorClaro, 0.75f), _fuenteFina);
        Fijar(_textoGradosRumbo.rectTransform, arribaCentro, centro, new Vector2(0f, -94f), new Vector2(120f, 26f));   // deja sitio a los iconos
    }

    private void ActualizarBrujula(float dt)
    {
        if (_marcasBrujula.Count == 0) return;

        Transform coche = _cuerpo != null ? _cuerpo.transform : (_motor != null ? _motor.transform : null);
        if (coche == null) return;

        // 0 = norte (+Z del mundo), 90 = este (+X)
        Vector3 delante = coche.forward;
        if (delante.x * delante.x + delante.z * delante.z > 0.0001f)
        {
            float rumbo = Mathf.Atan2(delante.x, delante.z) * Mathf.Rad2Deg;
            _rumbo = Mathf.Repeat(Mathf.LerpAngle(_rumbo, rumbo, 1f - Mathf.Exp(-12f * dt)), 360f);
        }

        float pixelesPorGrado = _anchoBrujula / _gradosBrujula;
        float mitad = _anchoBrujula * 0.5f;

        foreach (MarcaBrujula marca in _marcasBrujula)
        {
            float x = Mathf.DeltaAngle(_rumbo, marca.Angulo) * pixelesPorGrado;

            RectTransform r = marca.Grafico.rectTransform;
            r.anchoredPosition = new Vector2(x, r.anchoredPosition.y);

            // Se desvanece hacia los extremos de la cinta
            float borde = Mathf.Clamp01((mitad - Mathf.Abs(x)) / (mitad * 0.6f));
            marca.Grafico.color = Atenuado(_colorClaro, marca.Alfa * borde);
        }

        // Debajo, los grados. Si apuntas a un sitio, a qué distancia está
        int metros = ActualizarIconosBrujula(coche.position, pixelesPorGrado, mitad);
        int grados = Mathf.RoundToInt(_rumbo) % 360;
        int mostrar = metros >= 0 ? 1000 + metros : grados;   // a partir de 1000 son metros
        if (mostrar != _rumboMostrado)
        {
            _rumboMostrado = mostrar;
            _textoGradosRumbo.text = metros >= 0 ? metros + " m" : grados.ToString("000") + "°";
        }
    }

    // Coloca un icono por cada sitio cercano. Devuelve los metros al que tienes delante, o -1 si no hay ninguno
    private int ActualizarIconosBrujula(Vector3 coche, float pixelesPorGrado, float mitad)
    {
        float anguloMenor = AnguloApuntado;
        int metros = -1;

        foreach (MarcaMapa marca in MarcasMapa.Todas)
        {
            Vector3 hacia = marca.Punto - coche;
            float distancia = new Vector2(hacia.x, hacia.z).magnitude;
            bool siempre = marca.Alcance <= 0f;
            // Solo lo que se ve siempre: la tienda y tu marca del mapa. Los sitios de interés no ensucian la brújula
            bool visible = siempre && marca.Visible && distancia > 12f;

            _iconosBrujula.TryGetValue(marca, out Image icono);
            if (!visible)
            {
                if (icono != null) icono.enabled = false;
                continue;
            }

            if (icono == null)
            {
                icono = CrearImagen("Icono" + marca.Icono, _cintaBrujula, marca.Color);
                icono.sprite = MarcasMapa.SpriteDe(marca.Icono);
                Shadow sombra = icono.gameObject.AddComponent<Shadow>();
                sombra.effectColor = _colorSombra;
                sombra.effectDistance = new Vector2(1.5f, -2f);
                _iconosBrujula[marca] = icono;
            }
            icono.enabled = true;

            float angulo = Mathf.DeltaAngle(_rumbo, Mathf.Atan2(hacia.x, hacia.z) * Mathf.Rad2Deg);
            float x = angulo * pixelesPorGrado;
            float alfa = Mathf.Clamp01((mitad - Mathf.Abs(x)) / (mitad * 0.4f));
            if (siempre)
            {
                // La base no se pierde nunca: si queda fuera, espera en el extremo
                x = Mathf.Clamp(x, -mitad, mitad);
                alfa = Mathf.Max(alfa, 0.45f);
            }
            else
            {
                alfa *= Mathf.Clamp01((marca.Alcance - distancia) / (marca.Alcance * 0.15f));   // aparece poco a poco
            }

            // Más grande cuanto más cerca
            float lado = siempre ? 24f : Mathf.Lerp(30f, 18f, distancia / marca.Alcance);
            Fijar(icono.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, AlturaIconos), new Vector2(lado, lado));
            icono.color = Atenuado(marca.Color, alfa);

            if (Mathf.Abs(angulo) < anguloMenor)
            {
                anguloMenor = Mathf.Abs(angulo);
                metros = Mathf.RoundToInt(distancia / 5f) * 5;   // de 5 en 5, para que no baile
            }
        }
        return metros;
    }

    // ---------------------------------------------------------------- avisos del mundo, encargos y foto

    // Iconos y un número bajo la brújula: [rampa] 23 m +15 $. El último sustituye al anterior (partes: ver FilaIconos)
    public void Avisar(Color color, params object[] partes)
    {
        _nota = partes ?? new object[0];
        _colorNota = color;
        _notaNacida = Time.unscaledTime;
        _notaHasta = _notaNacida + DuracionNota;
        if (_filaNota == null) return;
        _filaNota.Color = color;
        _filaNota.Poner(_nota);
    }

    // Línea fija encima de los indicadores mientras dura algo: [persona] 45 $. Sin partes, se quita
    public void PonerEncargo(string clave, params object[] partes)
    {
        int i = _encargos.FindIndex(e => e.Key == clave);
        if (partes == null || partes.Length == 0) { if (i >= 0) _encargos.RemoveAt(i); }
        else if (i >= 0) _encargos[i] = new KeyValuePair<string, object[]>(clave, partes);
        else _encargos.Add(new KeyValuePair<string, object[]>(clave, partes));
        RefrescarEncargos();
    }

    // La foto del mapa del tesoro, arriba a la izquierda, hasta que se quite
    public void MostrarFoto(Texture2D foto, string pie)
    {
        _foto = foto;
        _pieFoto = pie;
        _fotoNacida = Time.unscaledTime;
        ConstruirFoto();
    }

    public void QuitarFoto()
    {
        _foto = null;
        if (_marcoFoto != null) Destroy(_marcoFoto.gameObject);
        _marcoFoto = null;
    }

    private void ConstruirNotas(Transform padre)
    {
        bool colina = _estilo == EstiloHud.Colina;
        Vector2 arribaCentro = new Vector2(0.5f, 1f);

        _filaNota = FilaIconos.Crear("Nota", padre, 40, TextAnchor.MiddleCenter, _colorNota, _fuenteGruesa);
        _filaNota.Colocar(arribaCentro, new Vector2(0f, colina ? -138f : -40f));
        _filaNota.Poner(_nota);
        _filaNota.Alfa = 0f;

        // Encima de los inclinómetros en Colina; encima de los paneles en los demás
        _cajaEncargos = new GameObject("Encargos", typeof(RectTransform)).GetComponent<RectTransform>();
        _cajaEncargos.SetParent(padre, false);
        Fijar(_cajaEncargos, Vector2.zero, Vector2.zero, new Vector2(_margen.x + 12f, colina ? _margen.y + 116f : 180f), new Vector2(600f, 70f));
        RefrescarEncargos();

        ConstruirFoto();
    }

    private void RefrescarEncargos()
    {
        if (_cajaEncargos == null) return;
        for (int i = _cajaEncargos.childCount - 1; i >= 0; i--) Destroy(_cajaEncargos.GetChild(i).gameObject);

        // Una fila por encargo, de abajo arriba
        for (int i = 0; i < _encargos.Count; i++)
        {
            FilaIconos fila = FilaIconos.Crear("Encargo", _cajaEncargos, 32, TextAnchor.MiddleLeft, _colorClaro, _fuenteGruesa);
            fila.Colocar(Vector2.zero, new Vector2(0f, 18f + i * 40f));
            fila.Poner(_encargos[i].Value);
        }
    }

    private void ConstruirFoto()
    {
        if (_marcoFoto != null) Destroy(_marcoFoto.gameObject);
        _marcoFoto = null;
        if (_foto == null || _lienzo == null) return;

        Vector2 arribaIzq = new Vector2(0f, 1f);
        Vector2 arribaCentro = new Vector2(0.5f, 1f);

        // Papel con la foto pegada, algo torcido
        Image marco = CrearImagen("FotoMapa", _lienzo.transform, new Color(0.93f, 0.87f, 0.74f));
        _marcoFoto = marco.rectTransform;
        Fijar(_marcoFoto, arribaIzq, new Vector2(0.5f, 0.5f), new Vector2(_margen.x + 160f, -_margen.y - 140f), new Vector2(304f, 250f));
        _marcoFoto.localRotation = Quaternion.Euler(0f, 0f, 2.5f);
        Shadow sombra = marco.gameObject.AddComponent<Shadow>();
        sombra.effectColor = new Color(0f, 0f, 0f, 0.4f);
        sombra.effectDistance = new Vector2(3f, -4f);

        GameObject objeto = new GameObject("Imagen", typeof(RectTransform), typeof(RawImage));
        objeto.transform.SetParent(_marcoFoto, false);
        RawImage imagen = objeto.GetComponent<RawImage>();
        imagen.texture = _foto;
        imagen.raycastTarget = false;
        Fijar(imagen.rectTransform, arribaCentro, arribaCentro, new Vector2(0f, -12f), new Vector2(280f, 194f));

        // Pie: [casa] ne, hacia dónde queda desde la base
        FilaIconos pie = FilaIconos.Crear("Pie", _marcoFoto, 24, TextAnchor.MiddleCenter, new Color(0.32f, 0.21f, 0.12f), _fuenteGruesa);
        pie.Sombra = false;
        pie.Colocar(new Vector2(0.5f, 0f), new Vector2(0f, 24f));
        pie.Poner(IconoMapa.Base, _pieFoto);
        ActualizarFoto();
    }

    // Entra con un pequeño rebote
    private void ActualizarFoto()
    {
        if (_marcoFoto == null) return;
        float t = Mathf.Clamp01((Time.unscaledTime - _fotoNacida) / 0.45f);
        _marcoFoto.localScale = Vector3.one * (1f - Mathf.Pow(1f - t, 3f) + 0.12f * Mathf.Sin(t * Mathf.PI));
    }

    private void ActualizarNota()
    {
        if (_filaNota == null) return;
        float ahora = Time.unscaledTime;
        float entrada = Mathf.Clamp01((ahora - _notaNacida) / 0.15f);
        float salida = Mathf.Clamp01((_notaHasta - ahora) / 0.5f);
        _filaNota.Alfa = _notaHasta > 0f ? Mathf.Min(entrada, salida) : 0f;
        _filaNota.transform.localScale = Vector3.one * (1f + 0.15f * (1f - entrada));
    }

    // Blanco en terreno normal, ámbar si está muy inclinado, rojo si va a volcar
    private void Tenir(List<Image> piezas, Text grados, float angulo)
    {
        Color color = _colorClaro;
        if (angulo >= _anguloPeligro)
            color = Color.Lerp(_colorRojo, _colorClaro, Mathf.PingPong(Time.unscaledTime * 3f, 0.5f));
        else if (angulo >= _anguloAviso)
            color = Color.Lerp(_colorAmbar, _colorRojo, Mathf.InverseLerp(_anguloAviso, _anguloPeligro, angulo));

        foreach (Image pieza in piezas) pieza.color = color;
        grados.color = angulo >= _anguloAviso ? color : Atenuado(_colorClaro, 0.75f);
    }

    private static readonly string[] Cardinales = { "n", "ne", "e", "se", "s", "so", "o", "no" };

    private static Color Atenuado(Color c, float alfa)
    {
        return new Color(c.r, c.g, c.b, c.a * alfa);
    }

    private string Txt(string texto)
    {
        return _minusculas ? texto.ToLower() : texto;
    }

    // El panel del dinero (DineroUI) se adapta al estilo Colina, y vuelve a su aspecto con los demás
    private void EstilizarDinero()
    {
        DineroUI dinero = FindFirstObjectByType<DineroUI>();
        if (dinero == null) return;
        dinero.EstiloMinimo(_estilizarDinero && _estilo == EstiloHud.Colina, _fuenteGruesa, _colorClaro, _colorSombra);
    }

    // Texto con letra redondeada y sombra suave (sin contorno)
    private Text CrearTextoSuave(string nombre, Transform padre, int tamano, TextAnchor alineacion, Color color, Font fuente)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Shadow));
        objeto.transform.SetParent(padre, false);

        Text texto = objeto.GetComponent<Text>();
        texto.font = fuente;
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.color = color;
        texto.raycastTarget = false;
        texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        texto.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow sombra = objeto.GetComponent<Shadow>();
        sombra.effectColor = _colorSombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
        return texto;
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
    private static Sprite _placa, _barraFondo, _relleno, _disco, _anillo, _surtidor;

    public static Sprite Surtidor { get { if (_surtidor == null) _surtidor = CrearSurtidor(); return _surtidor; } }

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

    // Surtidor de gasolina: silueta blanca (se tiñe con Image.color) con cuerpo, ventana, peana y manguera
    private static Sprite CrearSurtidor()
    {
        const int n = 64;
        Texture2D tex = Nueva(n, n);
        Color32[] px = new Color32[n * n];

        Vector2[] manguera =
        {
            new Vector2(36f, 28f), new Vector2(45f, 28f), new Vector2(45f, 15f), new Vector2(49f, 11f),
            new Vector2(53f, 11f), new Vector2(57f, 15f), new Vector2(57f, 41f), new Vector2(47f, 53f)
        };

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);

                float cuerpo = DistanciaCaja(p, new Vector2(23f, 34f), new Vector2(14f, 26f), 4f);
                float ventana = DistanciaCaja(p, new Vector2(23f, 45f), new Vector2(8f, 7f), 1.5f);
                float peana = DistanciaCaja(p, new Vector2(23f, 5f), new Vector2(19f, 3.5f), 1.5f);
                float d = Mathf.Min(Mathf.Max(cuerpo, -ventana), peana);

                for (int i = 0; i < manguera.Length - 1; i++)
                    d = Mathf.Min(d, DistanciaSegmento(p, manguera[i], manguera[i + 1]) - 2.5f);

                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    // Distancia con signo a un rectángulo de esquinas redondeadas (negativa = dentro)
    private static float DistanciaCaja(Vector2 p, Vector2 centro, Vector2 medio, float radio)
    {
        float qx = Mathf.Abs(p.x - centro.x) - medio.x + radio;
        float qy = Mathf.Abs(p.y - centro.y) - medio.y + radio;
        float fuera = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
        return fuera + Mathf.Min(Mathf.Max(qx, qy), 0f) - radio;
    }

    private static float DistanciaSegmento(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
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
