using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// La parada en la tienda, sin pantallas ni clientes. Al pararte dentro del aro de la base salen, junto al coche,
// unos botones de iconos que se pulsan con el ratón, el teclado o el mando (ver Controles):
//   [E/X]  [maletero] +124 $   vende todo el maletero a su precio base; las piezas vuelan al puesto y se cobran
//   [G/Y]  [surtidor] -12 $    llena el depósito con la cartera; si no llega, echa lo que se pueda pagar
//   [R/↑]  [coche] +120 $      arregla el coche remolcado, solo si llevas sus piezas en el maletero
// Al arrancar se quitan solos: el coche nunca se bloquea.
public class TiendaModo : MonoBehaviour
{
    [Header("Referencias (si se dejan vacías, se buscan solas)")]
    [SerializeField] private TiendaDestino _tienda;
    [SerializeField] private Cartera _cartera;
    [SerializeField] private GasolinaCoche _gasolina;

    [Header("Gasolina")]
    [SerializeField, Min(1)] private int _precioDepositoLleno = 40;   // $ que cuesta llenar el depósito desde vacío

    [Header("Botones junto al coche")]
    [SerializeField] private float _velocidadParado = 1.5f;   // m/s: por debajo cuenta como parado
    [SerializeField] private float _esperaParado = 0.3f;      // s parado antes de que salgan
    [SerializeField] private float _separacion = 3.2f;        // m a la derecha del coche, según se ve en pantalla
    [SerializeField] private float _velocidadFundido = 6f;    // alfa por segundo
    [SerializeField] private float _duracionResultado = 2.5f; // s con lo vendido, repostado o arreglado

    private const int Tamano = 34;
    private const float Fila = 46f;

    private SalidaManager _salida;
    private InventarioCoche _maletero;
    private DescargaBotin _descarga;
    private EncargosTaller _taller;
    private Rigidbody _coche;
    private Camera _camara;

    private Canvas _lienzo;
    private CanvasGroup _grupo;
    private RectTransform _panel;
    private Button _botonVender, _botonGasolina, _botonArreglar;
    private FilaIconos _filaVender, _filaGasolina, _filaArreglar, _filaResultado;

    private float _parado;            // s que llevas parado en la base
    private bool _visible;
    private bool _vendiendo;
    private int _vendido;             // $ de la venta en curso
    private float _resultadoHasta;
    private bool _listo;

    // Para afinar precios: cómo ha ido el viaje (se escribe en la consola al llegar)
    private bool _hayViaje;
    private int _dineroAlSalir;
    private float _gasolinaAlSalir;
    private float _horaSalida;

    private void Awake()
    {
        if (_tienda == null) _tienda = FindFirstObjectByType<TiendaDestino>();
        if (_cartera == null) _cartera = FindFirstObjectByType<Cartera>();
        if (_gasolina == null) _gasolina = FindFirstObjectByType<GasolinaCoche>();
        _salida = FindFirstObjectByType<SalidaManager>();
        _maletero = FindFirstObjectByType<InventarioCoche>();
        _descarga = FindFirstObjectByType<DescargaBotin>();
        _taller = FindFirstObjectByType<EncargosTaller>();   // solo existe si hay sitios de interés en la escena
        MotorCoche motor = FindFirstObjectByType<MotorCoche>();
        if (motor != null) _coche = motor.GetComponent<Rigidbody>();

        if (_tienda == null || _cartera == null || _gasolina == null || _maletero == null || _coche == null)
        {
            Debug.LogError("TiendaModo: falta la TiendaDestino, la Cartera, el coche o su gasolina o maletero en la escena.", this);
            enabled = false;
            return;
        }

        AsegurarEventSystem();
        Construir();
        _listo = true;
    }

    private void OnEnable()
    {
        if (!_listo) return;
        _cartera.Cambiado += AlCambiarDinero;
        _maletero.Cambiado += Refrescar;
        _tienda.Vendido += AlVender;
        if (_taller != null) _taller.Cambiado += Refrescar;
        if (_salida != null)
        {
            _salida.NuevaSalida += AlSalir;
            _salida.Llegada += AlLlegar;
        }
    }

    private void OnDisable()
    {
        if (!_listo) return;
        _cartera.Cambiado -= AlCambiarDinero;
        _maletero.Cambiado -= Refrescar;
        _tienda.Vendido -= AlVender;
        if (_taller != null) _taller.Cambiado -= Refrescar;
        if (_salida != null)
        {
            _salida.NuevaSalida -= AlSalir;
            _salida.Llegada -= AlLlegar;
        }
    }

    // ---------- Cuándo se ven ----------

    private void Update()
    {
        // Salen al pararte en la base; con el mapa abierto (juego en pausa) no se tocan
        bool enBase = _salida == null || _salida.EnBase;
        bool quieto = _coche.linearVelocity.magnitude < _velocidadParado;
        _parado = enBase && quieto ? _parado + Time.deltaTime : 0f;

        bool visible = enBase && _parado >= _esperaParado;
        if (visible && !_visible) Refrescar();
        _visible = visible;

        float objetivo = visible || _vendiendo ? 1f : 0f;
        _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, objetivo, _velocidadFundido * Time.unscaledDeltaTime);
        _grupo.blocksRaycasts = _grupo.interactable = visible && Time.timeScale > 0f;

        if (!_vendiendo && _resultadoHasta > 0f && Time.unscaledTime > _resultadoHasta)
        {
            _resultadoHasta = 0f;
            _filaResultado.Vaciar();
        }

        if (!_grupo.interactable) return;
        if (Controles.Pulsado(Accion.Vender)) Vender();
        if (Controles.Pulsado(Accion.Gasolina)) ComprarGasolina();
        if (Controles.Pulsado(Accion.Arreglar)) ArreglarCoche();
    }

    // Después de que el coche y la cámara se hayan movido
    private void LateUpdate()
    {
        if (!_listo || _grupo.alpha <= 0f) return;
        if (_camara == null || !_camara.isActiveAndEnabled) _camara = Camera.main;
        if (_camara == null) return;

        Vector3 pantalla = _camara.WorldToScreenPoint(_coche.position + _camara.transform.right * _separacion);
        if (pantalla.z <= 0f) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_lienzo.transform, pantalla, null, out Vector2 local))
            _panel.anchoredPosition = local;
    }

    // ---------- Botones ----------

    private void AlCambiarDinero(int total, int cambio) => Refrescar();

    private void Refrescar()
    {
        if (!_listo) return;

        int valor = ValorMaletero();
        UiMinima.Activar(_botonVender, valor > 0 && !_vendiendo);
        _filaVender.Poner(Accion.Vender, IconoMapa.Maletero, "+" + valor + UiMinima.Moneda);

        ActualizarGasolina();

        // Arreglar: solo si hay un coche esperando y llevas sus piezas
        bool arreglar = _taller != null && _taller.PuedeArreglar() && !_vendiendo;
        _botonArreglar.gameObject.SetActive(arreglar);
        if (arreglar) _filaArreglar.Poner(Accion.Arreglar, IconoMapa.Coche, "+" + _taller.Pago() + UiMinima.Moneda);
    }

    private int ValorMaletero()
    {
        int valor = 0;
        foreach (KeyValuePair<MaterialChatarra, int> par in _maletero.Contenido) valor += par.Key.ValorBase * par.Value;
        return valor;
    }

    private void Mostrar(Color color, params object[] partes)
    {
        _filaResultado.Color = color;
        _filaResultado.Poner(partes);
        _resultadoHasta = Time.unscaledTime + _duracionResultado;
    }

    // ---------- Vender ----------

    private void Vender()
    {
        if (_vendiendo || ValorMaletero() <= 0) return;
        StartCoroutine(VenderTodo());
    }

    // Las piezas vuelan al puesto y cada una se cobra al llegar: el "+X $" va subiendo
    private IEnumerator VenderTodo()
    {
        _vendiendo = true;
        _vendido = 0;
        List<KeyValuePair<MaterialChatarra, int>> lote = _maletero.Instantanea();
        Refrescar();
        Mostrar(UiMinima.Verde, "+0" + UiMinima.Moneda);

        if (_descarga != null)
        {
            yield return _descarga.Descargar(lote, _maletero, _coche.transform, _tienda);
        }
        else
        {
            foreach (KeyValuePair<MaterialChatarra, int> par in lote)
            {
                if (_maletero.TryQuitar(par.Key, par.Value)) _tienda.Recibir(par.Key, par.Value);
            }
        }

        // Al final, lo vendido: +124 $  [metal] x6  [goma] x2
        List<object> partes = new List<object> { "+" + _vendido + UiMinima.Moneda };
        foreach (KeyValuePair<MaterialChatarra, int> par in lote)
        {
            partes.Add("  ");
            partes.Add(UiMinima.Material(par.Key));
            partes.Add("x" + par.Value);
        }
        _vendiendo = false;
        Mostrar(UiMinima.Verde, partes.ToArray());
        Refrescar();
    }

    private void AlVender(MaterialChatarra material, int unidades, int dinero)
    {
        _vendido += dinero;
        if (_vendiendo) Mostrar(UiMinima.Verde, "+" + _vendido + UiMinima.Moneda);
    }

    // ---------- Gasolina ----------

    // Cuántas unidades de gasolina puedes comprar ahora: las que faltan, o las que te dé el dinero
    private int UnidadesComprables()
    {
        float falta = _gasolina.Capacidad - _gasolina.Actual;
        if (falta < 0.5f) return 0;

        float quePuedesPagar = _cartera.Dinero * _gasolina.Capacidad / _precioDepositoLleno;
        return Mathf.Min(Mathf.CeilToInt(falta), Mathf.FloorToInt(quePuedesPagar));
    }

    // Lo que cuestan esas unidades, redondeado hacia arriba (como mínimo 1)
    private int Coste(int unidades)
    {
        return Mathf.Max(1, Mathf.CeilToInt(unidades * _precioDepositoLleno / _gasolina.Capacidad));
    }

    private void ActualizarGasolina()
    {
        float falta = _gasolina.Capacidad - _gasolina.Actual;
        int unidades = UnidadesComprables();
        UiMinima.Activar(_botonGasolina, unidades > 0);

        // [G] [surtidor] -12 $ lo llena; si no llega el dinero, +40% -12 $. Lleno: ✓, apagado
        if (falta < 0.5f) _filaGasolina.Poner(Accion.Gasolina, HudSprites.Surtidor, IconoMapa.Ok);
        else if (unidades <= 0) _filaGasolina.Poner(Accion.Gasolina, HudSprites.Surtidor, "-" + Coste(Mathf.CeilToInt(falta)) + UiMinima.Moneda);
        else if (unidades < Mathf.CeilToInt(falta)) _filaGasolina.Poner(Accion.Gasolina, HudSprites.Surtidor, "+" + Mathf.RoundToInt(100f * unidades / _gasolina.Capacidad) + "%", "-" + Coste(unidades) + UiMinima.Moneda);
        else _filaGasolina.Poner(Accion.Gasolina, HudSprites.Surtidor, "-" + Coste(unidades) + UiMinima.Moneda);
    }

    private void ComprarGasolina()
    {
        int unidades = UnidadesComprables();
        if (unidades <= 0) return;

        int coste = Coste(unidades);
        bool lleno = unidades >= _gasolina.Capacidad - _gasolina.Actual;
        if (!_cartera.TryPagar(coste)) return;

        if (lleno) _gasolina.RellenarTodo();   // al 100 %, sin decimales que se queden por el camino
        else _gasolina.Rellenar(unidades);
        if (!_vendiendo) Mostrar(UiMinima.Claro, HudSprites.Surtidor, "-" + coste + UiMinima.Moneda);
        Refrescar();
    }

    // ---------- Taller ----------

    private void ArreglarCoche()
    {
        if (_vendiendo || _taller == null || !_taller.PuedeArreglar()) return;
        int pago = _taller.Pago();
        _taller.Arreglar();
        Mostrar(UiMinima.Verde, IconoMapa.Coche, "+" + pago + UiMinima.Moneda);
    }

    // ---------- Cómo ha ido el viaje (para ajustar precios) ----------

    private void AlSalir()
    {
        _hayViaje = true;
        _dineroAlSalir = _cartera.Dinero;
        _gasolinaAlSalir = _gasolina.Actual;
        _horaSalida = Time.time;
    }

    private void AlLlegar()
    {
        if (!_hayViaje) return;
        _hayViaje = false;

        float gastada = Mathf.Max(0f, _gasolinaAlSalir - _gasolina.Actual);
        int reponer = gastada > 0.5f ? Coste(Mathf.CeilToInt(gastada)) : 0;
        Debug.Log($"Viaje de {Time.time - _horaSalida:0} s: maletero {ValorMaletero()} $, cobrado por el camino " +
                  $"{_cartera.Dinero - _dineroAlSalir} $, gasolina gastada {Mathf.RoundToInt(100f * gastada / _gasolina.Capacidad)} % " +
                  $"(reponerla cuesta {reponer} $; llenar desde vacío, {_precioDepositoLleno} $)", this);
    }

    // ---------- Construcción ----------

    // Los botones necesitan un EventSystem, y con el Input System nuevo tiene que llevar
    // InputSystemUIInputModule (no el StandaloneInputModule antiguo)
    private void AsegurarEventSystem()
    {
        EventSystem sistema = FindFirstObjectByType<EventSystem>();
        if (sistema == null) sistema = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

        StandaloneInputModule antiguo = sistema.GetComponent<StandaloneInputModule>();
        if (antiguo != null) Destroy(antiguo);

        if (sistema.GetComponent<InputSystemUIInputModule>() == null)
            sistema.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    private void Construir()
    {
        GameObject objeto = new GameObject("CanvasTienda", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        objeto.transform.SetParent(transform, false);

        _lienzo = objeto.GetComponent<Canvas>();
        _lienzo.renderMode = RenderMode.ScreenSpaceOverlay;
        _lienzo.sortingOrder = 50;   // sobre el HUD de conducción, bajo el fin de salida (100) y el mapa grande (200)

        CanvasScaler escalador = objeto.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        _grupo = objeto.GetComponent<CanvasGroup>();
        _grupo.alpha = 0f;
        _grupo.interactable = _grupo.blocksRaycasts = false;

        // Un punto que sigue al coche; las filas crecen hacia la derecha desde él
        _panel = new GameObject("JuntoAlCoche", typeof(RectTransform)).GetComponent<RectTransform>();
        _panel.SetParent(objeto.transform, false);
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
        _panel.sizeDelta = Vector2.zero;

        Vector2 centro = new Vector2(0.5f, 0.5f);
        _filaResultado = FilaIconos.Crear("Resultado", _panel, Tamano, TextAnchor.MiddleLeft, UiMinima.Verde);
        _filaResultado.Colocar(centro, new Vector2(0f, Fila * 1.5f));

        _botonVender = UiMinima.CrearBotonFila("Vender", _panel, Tamano, TextAnchor.MiddleLeft, Vender, out _filaVender);
        _filaVender.Colocar(centro, new Vector2(0f, Fila * 0.5f));

        _botonGasolina = UiMinima.CrearBotonFila("Gasolina", _panel, Tamano, TextAnchor.MiddleLeft, ComprarGasolina, out _filaGasolina);
        _filaGasolina.Colocar(centro, new Vector2(0f, -Fila * 0.5f));

        _botonArreglar = UiMinima.CrearBotonFila("Arreglar", _panel, Tamano, TextAnchor.MiddleLeft, ArreglarCoche, out _filaArreglar);
        _filaArreglar.Colocar(centro, new Vector2(0f, -Fila * 1.5f));
        _botonArreglar.gameObject.SetActive(false);
    }
}
