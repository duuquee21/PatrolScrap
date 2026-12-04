using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class TiendaModo : MonoBehaviour
{
    [Header("Referencias (si se dejan vacías, se buscan solas)")]
    [SerializeField] private TiendaDestino _tienda;
    [SerializeField] private Cartera _cartera;
    [SerializeField] private GasolinaCoche _gasolina;
    [SerializeField] private Mostrador _mostrador;
    [SerializeField] private VistaPaisaje _vista;   // opcional: si no hay, el paisaje es un fondo de color

    [Header("Gasolina")]
    [SerializeField, Min(1)] private int _precioGasolina = 2;   // € por cada unidad del depósito

    [Header("Fondo de la tienda")]
    [SerializeField] private bool _usarMundoEnVivo = false;   // false: se ve el dibujo Fondo.png; true: el mundo 3D por la ventana
    [SerializeField] private Color _colorTelon = new Color(0.08f, 0.06f, 0.05f, 1f);    // lo que rodea la escena si la pantalla no es 16:9

    [Header("Colores")]
    [SerializeField] private Color _colorPanel = new Color(0.14f, 0.11f, 0.10f, 1f);    // marrón oscuro
    [SerializeField] private Color _colorArena = new Color(0.93f, 0.80f, 0.55f, 1f);    // paisaje sin cámara
    [SerializeField] private Color _colorSuelo = new Color(0.84f, 0.66f, 0.38f, 1f);    // franja de suelo sin cámara
    [SerializeField] private Color _colorBoton = new Color(0.69f, 0.29f, 0.08f, 1f);    // naranja
    [SerializeField] private Color _colorAceptar = new Color(0.20f, 0.55f, 0.30f, 1f);  // verde
    [SerializeField] private Color _colorRechazar = new Color(0.65f, 0.20f, 0.18f, 1f); // rojo
    [SerializeField] private Color _colorPedir = new Color(0.78f, 0.55f, 0.10f, 1f);    // ámbar

    [Header("Textos sobre la madera")]
    [SerializeField] private Color _colorTextoClaro = new Color(1f, 0.94f, 0.82f, 1f);  // crema
    [SerializeField] private Color _colorOferta = new Color(0.97f, 0.69f, 0.31f, 1f);   // ámbar claro
    [SerializeField] private Color _colorExito = new Color(0.50f, 0.90f, 0.45f, 1f);    // verde claro
    [SerializeField] private Color _colorFallo = new Color(1f, 0.45f, 0.38f, 1f);       // rojo claro

    [Header("Tiempos y texto")]
    [SerializeField] private float _velocidadFundido = 3f;       // alfa por segundo
    [SerializeField] private float _pausaEntreClientes = 0.9f;   // s mostrando el resultado
    [SerializeField] private int _tamanoTexto = 34;

    private const string Moneda = " €";   // cambia aquí el símbolo si quieres otro
    private const float AlturaFila = 38f;
    private const int TamanoFila = 22;
    private const string CarpetaArte = "UI_Tienda/";   // dentro de Assets/Resources

    // La ventana por la que se ve fuera, medida sobre el dibujo del interior (Interior.png).
    // Si cambias el dibujo, ajusta estos dos números
    private static readonly Vector2 PosHueco = new Vector2(-218f, 39f);
    private static readonly Vector2 TamHueco = new Vector2(739f, 332f);

    private Font _fuente;          // para casi todo: Anton
    private Font _fuenteDialogo;   // para lo que dice el cliente: Crimson Text cursiva
    private bool UsaMundo { get { return _usarMundoEnVivo && _vista != null; } }
    private Sprite _spriteCirculo;
    private readonly Dictionary<string, Sprite> _spritesCliente = new Dictionary<string, Sprite>();
    private CanvasGroup _grupo;
    private Color _colorOscuro = new Color(0.14f, 0.11f, 0.10f);

    // Cartera y stock
    private Text _textoDinero;
    private RectTransform _contenedorFilas;
    private Text _textoTotal;

    // Cliente
    private GameObject _grupoCliente;
    private Image _imagenCliente;
    private Image _imagenCabeza;
    private Image _imagenCuerpo;
    private Text _textoTipo;
    private Text _textoFrase;
    private Coroutine _efectoRetrato;

    // Selector de precio
    private int _precioElegido;          // lo que pides por unidad
    private bool _botonesActivos;        // si ahora se puede interactuar (hay un cliente esperando)
    private Text _textoSelector;
    private Button _botonMenos;
    private Button _botonMas;
    private Vector2 _posRetrato;

    // Información del trato y caja
    private Text _textoRestantes;
    private Text _textoQuiere;
    private Text _textoOfrece;
    private Text _textoMercado;
    private Text _textoResultado;
    private Text _textoCaja;

    // Botones
    private Button _botonAceptar;
    private Button _botonPedir;
    private Button _botonRechazar;

    // Gasolina
    private Text _textoGasolina;
    private Button _botonGasolina;
    private Text _etiquetaGasolina;

    private Canvas _canvasHud;   // el HUD de dinero de la conducción, que se esconde mientras la tienda está abierta
    private bool _hudOculto;

    private Coroutine _pendiente;
    private bool _abierta;
    private bool _listo;
    private bool _textosRefrescados;

    private void Awake()
    {
        if (_tienda == null) _tienda = FindFirstObjectByType<TiendaDestino>();
        if (_cartera == null) _cartera = FindFirstObjectByType<Cartera>();
        if (_gasolina == null) _gasolina = FindFirstObjectByType<GasolinaCoche>();
        if (_vista == null) _vista = FindFirstObjectByType<VistaPaisaje>();
        if (_mostrador == null) _mostrador = GetComponent<Mostrador>();
        if (_mostrador == null) _mostrador = gameObject.AddComponent<Mostrador>();

        if (_tienda == null || _cartera == null || _gasolina == null)
        {
            Debug.LogError("TiendaModo: falta la TiendaDestino, la Cartera o la GasolinaCoche en la escena.", this);
            enabled = false;
            return;
        }

        // Las fuentes están en Assets/Resources/UI_Tienda/Fuentes. Si faltan, se usa la de Unity
        Font integrada = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _fuente = Resources.Load<Font>(CarpetaArte + "Fuentes/Anton-Regular");
        if (_fuente == null) _fuente = integrada;
        _fuenteDialogo = Resources.Load<Font>(CarpetaArte + "Fuentes/CrimsonText-Italic");
        if (_fuenteDialogo == null) _fuenteDialogo = _fuente;
        _spriteCirculo = CrearSpriteCirculo(128);
        _colorPanel.a = 1f;   // paneles opacos: si no, se transparenta el HUD de debajo
        AsegurarEventSystem();
        ConstruirInterfaz();
        Ocultar();
        _listo = true;
    }

    private void OnEnable()
    {
        if (!_listo) return;
        _tienda.StockCambiado += Redibujar;
        _cartera.Cambiado += AlCambiarDinero;
        _mostrador.ClienteNuevo += AlLlegarCliente;
        _mostrador.PrecioCambiado += AlCambiarPrecio;
        _mostrador.Atendido += AlAtender;
        _mostrador.TardeTerminada += AlTerminarTarde;
        _mostrador.ClienteReacciona += AlReaccionarCliente;
    }

    private void OnDisable()
    {
        if (!_listo) return;
        _tienda.StockCambiado -= Redibujar;
        _cartera.Cambiado -= AlCambiarDinero;
        _mostrador.ClienteNuevo -= AlLlegarCliente;
        _mostrador.PrecioCambiado -= AlCambiarPrecio;
        _mostrador.Atendido -= AlAtender;
        _mostrador.TardeTerminada -= AlTerminarTarde;
        _mostrador.ClienteReacciona -= AlReaccionarCliente;
    }

    // SalidaManager lo usa con: yield return modoTienda.Abrir();
    // El código se queda esperando aquí hasta que el jugador cierre la tienda
    public IEnumerator Abrir()
    {
        _abierta = true;
        RefrescarTextos();
        Redibujar();
        AlCambiarDinero(_cartera.Dinero, 0);
        LimpiarMostrador();
        if (UsaMundo) _vista.Mostrar(true);
        OcultarHud();

        // Fundido de entrada
        _grupo.interactable = true;
        _grupo.blocksRaycasts = true;
        while (_grupo.alpha < 1f)
        {
            _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, 1f, _velocidadFundido * Time.unscaledDeltaTime);
            yield return null;
        }

        // Cuando ya se ve la tienda, entra el primer cliente
        _mostrador.Empezar();

        // Esperamos a que se pulse el botón
        while (_abierta) yield return null;

        Ocultar();
    }

    private void Cerrar()
    {
        _abierta = false;
    }

    private void Ocultar()
    {
        if (_pendiente != null)
        {
            StopCoroutine(_pendiente);
            _pendiente = null;
        }

        if (UsaMundo) _vista.Mostrar(false);
        MostrarHud();
        _grupo.alpha = 0f;
        _grupo.interactable = false;
        _grupo.blocksRaycasts = false;
    }

    // El dinero de la conducción se dibuja encima de todo y se cuela en la tienda: lo apagamos mientras está abierta
    private void OcultarHud()
    {
        if (_canvasHud == null)
        {
            // El HUD crea su propio lienzo con este nombre, hijo de DineroUI
            DineroUI hud = FindFirstObjectByType<DineroUI>();
            if (hud != null)
            {
                Transform lienzo = hud.transform.Find("CanvasDinero");
                if (lienzo != null) _canvasHud = lienzo.GetComponent<Canvas>();
            }
        }

        if (_canvasHud == null || _hudOculto) return;
        _canvasHud.enabled = false;
        _hudOculto = true;
    }

    private void MostrarHud()
    {
        if (!_hudOculto) return;
        if (_canvasHud != null) _canvasHud.enabled = true;
        _hudOculto = false;
    }

    // Los textos que se crean con su contenido ya puesto se dibujan con la resolución del momento
    // de crearlos, antes de que el lienzo se ajuste a la pantalla, y salen borrosos.
    // Apagarlos y encenderlos una vez, con el lienzo ya escalado, hace que se redibujen bien
    private void RefrescarTextos()
    {
        if (_textosRefrescados) return;
        _textosRefrescados = true;

        Canvas.ForceUpdateCanvases();
        foreach (Text texto in GetComponentsInChildren<Text>(true))
        {
            texto.enabled = false;
            texto.enabled = true;
        }
    }

    // ---------- Gasolina ----------

    // Cuántas unidades de gasolina puedes comprar ahora: las que faltan, o las que te dé el dinero
    private int UnidadesComprables()
    {
        float falta = _gasolina.Capacidad - _gasolina.Actual;
        if (falta < 0.5f) return 0;

        int quePuedesPagar = _cartera.Dinero / _precioGasolina;
        return Mathf.Min(Mathf.CeilToInt(falta), quePuedesPagar);
    }

    // Se llama al abrir y cada vez que cambia el dinero o la gasolina
    private void ActualizarGasolina()
    {
        _textoGasolina.text = "GASOLINA  " + Mathf.RoundToInt(_gasolina.Actual) + " / " + Mathf.RoundToInt(_gasolina.Capacidad);

        float falta = _gasolina.Capacidad - _gasolina.Actual;
        int unidades = UnidadesComprables();

        if (falta < 0.5f)
        {
            _etiquetaGasolina.text = "DEPÓSITO LLENO";
            _botonGasolina.interactable = false;
        }
        else if (unidades <= 0)
        {
            _etiquetaGasolina.text = "SIN DINERO";
            _botonGasolina.interactable = false;
        }
        else
        {
            _etiquetaGasolina.text = "LLENAR  -" + (unidades * _precioGasolina) + Moneda;
            _botonGasolina.interactable = true;
        }
    }

    private void ComprarGasolina()
    {
        int unidades = UnidadesComprables();
        if (unidades <= 0) return;

        if (_cartera.TryPagar(unidades * _precioGasolina))
        {
            _gasolina.Rellenar(unidades);
            ActualizarGasolina();
        }
    }

    // ---------- Mostrador ----------

    private void ActivarBotones(bool activos)
    {
        _botonesActivos = activos;
        _botonAceptar.interactable = activos;
        _botonRechazar.interactable = activos;
        _botonMenos.interactable = activos;
        _botonMas.interactable = activos;
        RefrescarSelector();   // decide si "PEDIR MÁS" está activo y escribe el precio
    }

    private void ProponerPrecio()
    {
        _mostrador.Proponer(_precioElegido);
    }

    // Las flechas: suben o bajan el precio un paso, sin salirse de lo que permite el mostrador
    private void CambiarPrecio(int direccion)
    {
        int nuevo = _precioElegido + direccion * _mostrador.PasoPrecio;
        _precioElegido = Mathf.Clamp(nuevo, _mostrador.PrecioMinimo, _mostrador.PrecioMaximo);
        RefrescarSelector();
    }

    // Un precio igual a lo que ya ofrece no es pedir más, así que ese botón se apaga
    private void RefrescarSelector()
    {
        _textoSelector.text = _botonesActivos ? "PIDES:  " + _precioElegido + Moneda : "";
        _botonPedir.interactable = _botonesActivos && _precioElegido > _mostrador.PrecioMinimo;
    }

    // Se propone ya un paso por encima de lo que ofrece
    private void PrecioInicialDelSelector()
    {
        _precioElegido = Mathf.Min(_mostrador.PrecioMinimo + _mostrador.PasoPrecio, _mostrador.PrecioMaximo);
    }

    private void LimpiarMostrador()
    {
        _grupoCliente.SetActive(false);
        _textoRestantes.text = "";
        _textoQuiere.text = "";
        _textoOfrece.text = "";
        _textoMercado.text = "";
        _textoResultado.text = "";
        _textoCaja.text = "-";
        ActivarBotones(false);
    }

    private void AlLlegarCliente(Peticion p)
    {
        // El retrato del cliente. Si no hay arte para ese tipo, se usan dos círculos del color del tipo
        Sprite retrato = SpriteCliente(p.Perfil.Nombre);
        _imagenCliente.gameObject.SetActive(retrato != null);
        _imagenCuerpo.gameObject.SetActive(retrato == null);
        _imagenCabeza.gameObject.SetActive(retrato == null);
        if (retrato != null) _imagenCliente.sprite = retrato;

        _imagenCuerpo.color = p.Perfil.Color;
        _imagenCabeza.color = Color.Lerp(p.Perfil.Color, Color.white, 0.55f);
        _textoTipo.text = p.Perfil.Nombre.ToUpper();
        _textoFrase.text = "\"" + p.Frase + "\"";
        _grupoCliente.SetActive(true);

        if (_efectoRetrato != null) { StopCoroutine(_efectoRetrato); _efectoRetrato = null; }
        RestaurarRetrato();

        _textoRestantes.text = "Clientes que quedan:  " + _mostrador.ClientesRestantes;
        _textoQuiere.text = "Quiere:  " + p.Material.Nombre + "  x" + p.Cantidad;
        _textoMercado.text = "Precio habitual:  " + p.Material.ValorBase + Moneda + " por unidad";
        _textoResultado.text = "";
        MostrarOferta(p);

        PrecioInicialDelSelector();
        ActivarBotones(true);
    }

    // El cliente ha aceptado pagar más: actualizamos el precio y dejamos que el jugador decida
    private void AlCambiarPrecio(Peticion p)
    {
        MostrarOferta(p);
        _textoResultado.text = "Vale, acepta pagar más...";
        _textoResultado.color = _colorTextoClaro;
        PrecioInicialDelSelector();
        RefrescarSelector();
    }

    private void MostrarOferta(Peticion p)
    {
        _textoOfrece.text = "Ofrece:  " + p.PrecioUnidad + Moneda + " por unidad";
        _textoCaja.text = p.Total + Moneda;
    }

    private void AlAtender(ResultadoAtencion resultado, int dinero)
    {
        ActivarBotones(false);

        switch (resultado)
        {
            case ResultadoAtencion.Vendido:
                _textoResultado.text = "VENDIDO   +" + dinero + Moneda;
                _textoResultado.color = _colorExito;
                break;
            case ResultadoAtencion.SeMarcha:
                _textoResultado.text = "SE HA MARCHADO, TE HAS PASADO";
                _textoResultado.color = _colorFallo;
                break;
            default:
                _textoResultado.text = "RECHAZADO";
                _textoResultado.color = _colorFallo;
                break;
        }

        _pendiente = StartCoroutine(LlamarSiguiente());
    }

    // Una pequeña pausa para ver el resultado antes de que entre el siguiente
    private IEnumerator LlamarSiguiente()
    {
        yield return new WaitForSecondsRealtime(_pausaEntreClientes);
        _pendiente = null;
        if (_abierta) _mostrador.Siguiente();
    }

    private void AlTerminarTarde()
    {
        LimpiarMostrador();
        _textoResultado.text = "No quedan más clientes por hoy.";
        _textoResultado.color = _colorTextoClaro;
    }

    // El cliente reacciona a tu propuesta: cambia lo que dice y se mueve un poco
    private void AlReaccionarCliente(ReaccionCliente reaccion, string frase)
    {
        if (!string.IsNullOrEmpty(frase)) _textoFrase.text = "\"" + frase + "\"";

        if (_efectoRetrato != null) StopCoroutine(_efectoRetrato);
        _efectoRetrato = StartCoroutine(EfectoReaccion(reaccion));
    }

    // Contento: pequeño rebote. Duda: ladea la cabeza. Molesto o se va: tiembla y se pone rojo
    private IEnumerator EfectoReaccion(ReaccionCliente reaccion)
    {
        RectTransform rt = _imagenCliente.rectTransform;
        float duracion = reaccion == ReaccionCliente.Contento ? 0.35f : 0.55f;
        float tiempo = 0f;

        while (tiempo < duracion)
        {
            tiempo += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(tiempo / duracion);   // 0 al empezar, 1 al acabar
            float resto = 1f - k;

            switch (reaccion)
            {
                case ReaccionCliente.Contento:
                    rt.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(k * Mathf.PI));
                    break;
                case ReaccionCliente.Duda:
                    rt.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(k * Mathf.PI * 2f) * resto);
                    break;
                default:   // Molesto y SeVa
                    rt.anchoredPosition = _posRetrato + new Vector2(Mathf.Sin(k * 40f) * 10f * resto, 0f);
                    _imagenCliente.color = Color.Lerp(new Color(1f, 0.45f, 0.4f), Color.white, k);
                    break;
            }
            yield return null;
        }

        RestaurarRetrato();
        _efectoRetrato = null;
    }

    // Deja el retrato como al principio
    private void RestaurarRetrato()
    {
        RectTransform rt = _imagenCliente.rectTransform;
        rt.anchoredPosition = _posRetrato;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        _imagenCliente.color = Color.white;
    }

    // Se llama cada vez que cambia el dinero (y al abrir la tienda)
    private void AlCambiarDinero(int total, int cambio)
    {
        _textoDinero.text = "DINERO:  " + total + Moneda;
        ActualizarGasolina();   // el botón de gasolina depende del dinero
    }

    // ---------- Lista de stock ----------

    // Se llama al abrir la tienda y cada vez que cambia el stock
    private void Redibujar()
    {
        // 1. Borramos las filas antiguas
        for (int i = _contenedorFilas.childCount - 1; i >= 0; i--)
            Destroy(_contenedorFilas.GetChild(i).gameObject);

        // 2. Una fila por material con unidades, sumando lo que vale todo
        int fila = 0;
        int total = 0;
        foreach (KeyValuePair<MaterialChatarra, int> par in _tienda.Stock)
        {
            if (par.Value <= 0) continue;
            CrearFila(par.Key, par.Value, fila);
            total += par.Key.ValorBase * par.Value;
            fila++;
        }

        // 3. Si no hay nada, lo decimos
        if (fila == 0)
        {
            Text vacio = CrearTexto("Vacio", _contenedorFilas, "Sin existencias", TamanoFila, TextAnchor.MiddleLeft);
            vacio.color = new Color(1f, 1f, 1f, 0.5f);
            ColocarFila(vacio.rectTransform, 0f, 300f, 0f);
        }

        _textoTotal.text = "VALOR TOTAL:  " + total + Moneda;
    }

    private void CrearFila(MaterialChatarra material, int cantidad, int indice)
    {
        float y = -indice * AlturaFila;
        int subtotal = material.ValorBase * cantidad;

        // Cuadradito del color del material
        Image muestra = CrearImagen("Muestra", _contenedorFilas, material.Color);
        RectTransform rm = muestra.rectTransform;
        rm.anchorMin = rm.anchorMax = rm.pivot = new Vector2(0f, 1f);
        rm.sizeDelta = new Vector2(24f, 24f);
        rm.anchoredPosition = new Vector2(0f, y - 7f);

        // Nombre y precio por unidad
        Text nombre = CrearTexto("Nombre", _contenedorFilas, material.Nombre + "  (" + material.ValorBase + Moneda + ")", TamanoFila, TextAnchor.MiddleLeft);
        ColocarFila(nombre.rectTransform, 34f, 195f, y);

        // Cantidad
        Text num = CrearTexto("Cantidad", _contenedorFilas, "x" + cantidad, TamanoFila, TextAnchor.MiddleRight);
        ColocarFila(num.rectTransform, 229f, 50f, y);

        // Lo que vale todo ese montón
        Text valor = CrearTexto("Valor", _contenedorFilas, subtotal + Moneda, TamanoFila, TextAnchor.MiddleRight);
        ColocarFila(valor.rectTransform, 279f, 151f, y);
    }

    // Coloca un texto de una fila: x desde la izquierda, ancho y altura de la fila
    private void ColocarFila(RectTransform rect, float x, float ancho, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(ancho, AlturaFila);
        rect.anchoredPosition = new Vector2(x, y);
    }

    // ---------- EventSystem ----------

    // Los botones de Unity necesitan un EventSystem, y con el Input System nuevo
    // tiene que llevar InputSystemUIInputModule (no el StandaloneInputModule antiguo)
    private void AsegurarEventSystem()
    {
        EventSystem sistema = FindFirstObjectByType<EventSystem>();
        if (sistema == null)
        {
            sistema = new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
        }

        StandaloneInputModule antiguo = sistema.GetComponent<StandaloneInputModule>();
        if (antiguo != null) Destroy(antiguo);

        if (sistema.GetComponent<InputSystemUIInputModule>() == null)
            sistema.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    // ---------- Construcción ----------

    // Todas las posiciones son en píxeles de una pantalla de 1920x1080, contando desde el centro:
    // x positivo = derecha, y positivo = arriba.
    // Capas, de atrás hacia delante: mundo en vivo y cliente -> dibujo del interior (con el hueco
    // de la ventana transparente) -> cartel, paneles, textos y botones
    private void ConstruirInterfaz()
    {
        GameObject objetoCanvas = new GameObject("CanvasTiendaModo", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        objetoCanvas.transform.SetParent(transform, false);

        Canvas canvas = objetoCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // por encima de todo: fundido de fin de salida (100) y HUD de conducción

        CanvasScaler escalador = objetoCanvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        // Expand: la tienda de 1920x1080 siempre cabe entera, sea cual sea la forma de la pantalla
        escalador.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        _grupo = objetoCanvas.GetComponent<CanvasGroup>();

        // Telón: oscurece toda la pantalla, también los márgenes si no es 16:9
        Image telon = CrearImagen("Telon", objetoCanvas.transform, _colorTelon);
        telon.rectTransform.anchorMin = Vector2.zero;
        telon.rectTransform.anchorMax = Vector2.one;
        telon.rectTransform.offsetMin = Vector2.zero;
        telon.rectTransform.offsetMax = Vector2.zero;

        // La escena: un cuadro fijo de 1920x1080 en el centro, donde va todo lo demás
        GameObject objetoEscena = new GameObject("Escena", typeof(RectTransform));
        objetoEscena.transform.SetParent(telon.transform, false);
        Colocar(objetoEscena.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1920f, 1080f));
        Transform raiz = objetoEscena.transform;

        ConstruirPaisaje(raiz);     // detrás: el mundo y el cliente
        ConstruirInterior(raiz);    // encima: la tienda por dentro, con la ventana transparente
        ConstruirCartel(raiz);
        ConstruirCartera(raiz);
        ConstruirStock(raiz);
        ConstruirCaja(raiz);
        ConstruirInformacion(raiz);
        ConstruirBotones(raiz);
        ConstruirSelector(raiz);
    }

    // El dibujo de la tienda por dentro: ocupa toda la pantalla y tiene el hueco de la ventana transparente
    private void ConstruirInterior(Transform raiz)
    {
        Sprite arte = Arte("Interior");
        if (arte == null) return;   // sin arte se ve el telón oscuro alrededor de la ventana

        Image interior = CrearImagen("Interior", raiz, Color.white, arte);
        Colocar(interior.rectTransform, Vector2.zero, new Vector2(1920f, 1080f));
    }

    // El cartel colgado de la pared (ya está dibujado en el interior): solo ponemos el texto
    private void ConstruirCartel(Transform raiz)
    {
        Text texto = CrearTexto("TextoCartel", raiz, "TIENDA", _tamanoTexto, TextAnchor.MiddleCenter);
        texto.fontStyle = FontStyle.Normal;
        texto.color = new Color(0.23f, 0.14f, 0.08f);
        Colocar(texto.rectTransform, new Vector2(-588f, 357f), new Vector2(170f, 60f));
        texto.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);   // el cartel cuelga ligeramente torcido
    }

    // Arriba, sobre la pizarra: el dinero
    private void ConstruirCartera(Transform raiz)
    {
        Image caja = CrearImagen("Cartera", raiz, _colorPanel);
        UsarSliced(caja, Arte("Panel"), 12f);
        Colocar(caja.rectTransform, new Vector2(567f, 335f), new Vector2(420f, 64f));

        _textoDinero = CrearTexto("Dinero", caja.transform, "", _tamanoTexto - 4, TextAnchor.MiddleCenter);
        Colocar(_textoDinero.rectTransform, Vector2.zero, new Vector2(400f, 60f));
    }

    // Detrás del interior: el mundo en vivo (o un fondo de arena) visto por la ventana, y el cliente delante de él
    private void ConstruirPaisaje(Transform raiz)
    {
        // Un poco más grande que el hueco, para que el marco tape los bordes
        Vector2 tamanoVista = TamHueco + new Vector2(16f, 16f);

        Sprite arteFondo = Arte("Fondo");

        if (UsaMundo)
        {
            // El mundo en vivo: una imagen que muestra lo que ve la cámara extra
            GameObject objetoVista = new GameObject("PaisajeMundo", typeof(RectTransform), typeof(RawImage));
            objetoVista.transform.SetParent(raiz, false);

            RawImage vista = objetoVista.GetComponent<RawImage>();
            RenderTexture textura = _vista.Textura;
            vista.texture = textura;
            vista.raycastTarget = false;

            // La textura no tiene la forma del hueco: recortamos lo que sobra por los lados (o por arriba y abajo)
            float aspectoHueco = TamHueco.x / TamHueco.y;
            float aspectoTextura = (float)textura.width / textura.height;
            if (aspectoTextura > aspectoHueco)
            {
                float ancho = aspectoHueco / aspectoTextura;
                vista.uvRect = new Rect((1f - ancho) * 0.5f, 0f, ancho, 1f);
            }
            else
            {
                float alto = aspectoTextura / aspectoHueco;
                vista.uvRect = new Rect(0f, (1f - alto) * 0.5f, 1f, alto);
            }

            Colocar(vista.rectTransform, PosHueco, tamanoVista);
        }
        else if (arteFondo != null)
        {
            // Un dibujo fijo del desierto, visto por la ventana
            Image fondo = CrearImagen("Fondo", raiz, Color.white, arteFondo);
            Colocar(fondo.rectTransform, PosHueco, tamanoVista);
        }
        else
        {
            // Sin dibujo ni cámara: fondo de arena con una franja de suelo
            Image arena = CrearImagen("Paisaje", raiz, _colorArena);
            Colocar(arena.rectTransform, PosHueco, tamanoVista);

            Image suelo = CrearImagen("Suelo", raiz, _colorSuelo);
            Colocar(suelo.rectTransform, new Vector2(PosHueco.x, PosHueco.y - TamHueco.y * 0.3f), new Vector2(tamanoVista.x, TamHueco.y * 0.4f));
        }

        // Todo lo del cliente va en un grupo para mostrarlo y ocultarlo de golpe
        _grupoCliente = new GameObject("Cliente", typeof(RectTransform));
        _grupoCliente.transform.SetParent(raiz, false);
        RectTransform rg = _grupoCliente.GetComponent<RectTransform>();
        rg.anchorMin = rg.anchorMax = rg.pivot = new Vector2(0.5f, 0.5f);
        rg.anchoredPosition = Vector2.zero;
        rg.sizeDelta = Vector2.zero;

        // El cliente está fuera, de pie junto al borde de abajo de la ventana
        float suelo0 = PosHueco.y - TamHueco.y * 0.5f;   // y del borde de abajo del hueco
        float xCliente = PosHueco.x - 180f;

        // Retrato dibujado
        _imagenCliente = CrearImagen("Retrato", rg, Color.white);
        _imagenCliente.preserveAspect = true;
        Colocar(_imagenCliente.rectTransform, new Vector2(xCliente, suelo0 + 165f), new Vector2(300f, 330f));
        _posRetrato = _imagenCliente.rectTransform.anchoredPosition;
        // Sin arte para un tipo de cliente: dos círculos del color del tipo
        _imagenCuerpo = CrearImagen("Cuerpo", rg, Color.gray, _spriteCirculo);
        Colocar(_imagenCuerpo.rectTransform, new Vector2(xCliente, suelo0 + 80f), new Vector2(240f, 150f));

        _imagenCabeza = CrearImagen("Cabeza", rg, Color.white, _spriteCirculo);
        Colocar(_imagenCabeza.rectTransform, new Vector2(xCliente, suelo0 + 190f), new Vector2(130f, 130f));

        // El nombre del tipo, sobre la ropa, con contorno para que se lea sobre cualquier color
        _textoTipo = CrearTexto("Tipo", rg, "", _tamanoTexto - 4, TextAnchor.MiddleCenter);
        _textoTipo.fontStyle = FontStyle.Normal;
        Colocar(_textoTipo.rectTransform, new Vector2(xCliente, suelo0 + 42f), new Vector2(300f, 50f));
        Contorno(_textoTipo);

        // Bocadillo: dentro de la ventana, con la cola apuntando hacia el cliente
        Sprite arteBocadillo = Arte("Bocadillo");
        Image bocadillo = CrearImagen("Bocadillo", rg, new Color(1f, 1f, 1f, 0.95f), _spriteCirculo);
        Vector2 tamanoBocadillo = new Vector2(380f, 140f);
        if (arteBocadillo != null)
        {
            UsarSprite(bocadillo, arteBocadillo);
            tamanoBocadillo = new Vector2(380f, 380f * arteBocadillo.rect.height / arteBocadillo.rect.width);
        }
        Vector2 posBocadillo = new Vector2(PosHueco.x + 143f, suelo0 + 235f);
        Colocar(bocadillo.rectTransform, posBocadillo, tamanoBocadillo);

        _textoFrase = CrearTexto("Frase", rg, "", _tamanoTexto - 2, TextAnchor.MiddleCenter);
        _textoFrase.color = new Color(0.20f, 0.12f, 0.07f);
        _textoFrase.font = _fuenteDialogo;   // ya es cursiva de verdad
        _textoFrase.fontStyle = FontStyle.Normal;
        _textoFrase.resizeTextForBestFit = true;   // las frases largas se encogen para caber
        _textoFrase.resizeTextMinSize = 16;
        _textoFrase.resizeTextMaxSize = _tamanoTexto - 2;
        Colocar(_textoFrase.rectTransform, posBocadillo + new Vector2(0f, 8f), new Vector2(330f, 90f));
    }

    // A la derecha: el stock, sobre la pizarra de la pared
    private void ConstruirStock(Transform raiz)
    {
        Image panel = CrearImagen("PanelStock", raiz, _colorPanel);
        UsarSliced(panel, Arte("Panel"), 20f);
        Colocar(panel.rectTransform, new Vector2(567f, 125f), new Vector2(490f, 330f));

        Text cabecera = CrearTexto("CabeceraStock", panel.transform, "EN EXISTENCIAS", _tamanoTexto - 8, TextAnchor.MiddleCenter);
        Colocar(cabecera.rectTransform, new Vector2(0f, 135f), new Vector2(430f, 36f));

        // Zona donde van las filas (anclada arriba para que las filas bajen)
        GameObject filas = new GameObject("Filas", typeof(RectTransform));
        filas.transform.SetParent(panel.transform, false);
        _contenedorFilas = filas.GetComponent<RectTransform>();
        _contenedorFilas.anchorMin = _contenedorFilas.anchorMax = _contenedorFilas.pivot = new Vector2(0.5f, 1f);
        _contenedorFilas.sizeDelta = new Vector2(430f, 214f);
        _contenedorFilas.anchoredPosition = new Vector2(0f, -58f);

        _textoTotal = CrearTexto("Total", panel.transform, "", _tamanoTexto - 10, TextAnchor.MiddleCenter);
        _textoTotal.color = new Color(0.94f, 0.54f, 0.29f);   // naranja claro
        Colocar(_textoTotal.rectTransform, new Vector2(0f, -140f), new Vector2(430f, 36f));
    }

    // Abajo a la izquierda, sobre el mostrador: la caja registradora, con el total del trato
    private void ConstruirCaja(Transform raiz)
    {
        Image caja = CrearImagen("CajaRegistradora", raiz, _colorPanel);
        Sprite arte = Arte("Caja");
        Vector2 posicion = new Vector2(-440f, -265f);

        if (arte != null)
        {
            // La caja dibujada: el total sale en la pantallita oscura de arriba
            UsarSprite(caja, arte);
            float alto = 270f;
            Vector2 tamano = new Vector2(alto * arte.rect.width / arte.rect.height, alto);
            Colocar(caja.rectTransform, posicion, tamano);

            _textoCaja = CrearTexto("TotalCaja", caja.transform, "-", 26, TextAnchor.MiddleCenter);
            _textoCaja.fontStyle = FontStyle.Normal;
            _textoCaja.color = new Color(0.94f, 0.66f, 0.29f);
            _textoCaja.resizeTextForBestFit = true;   // el número se encoge si no cabe en la pantallita
            _textoCaja.resizeTextMinSize = 10;
            _textoCaja.resizeTextMaxSize = 26;
            Colocar(_textoCaja.rectTransform, new Vector2(tamano.x * -0.02f, tamano.y * 0.262f), new Vector2(tamano.x * 0.46f, tamano.y * 0.08f));
            return;
        }

        // Sin arte: panel oscuro con el total en grande
        Colocar(caja.rectTransform, posicion, new Vector2(260f, 260f));

        Text etiqueta = CrearTexto("EtiquetaCaja", caja.transform, "TOTAL DEL TRATO", _tamanoTexto - 12, TextAnchor.MiddleCenter);
        etiqueta.color = new Color(1f, 1f, 1f, 0.6f);
        Colocar(etiqueta.rectTransform, new Vector2(0f, 95f), new Vector2(240f, 40f));

        _textoCaja = CrearTexto("TotalCaja", caja.transform, "-", 48, TextAnchor.MiddleCenter);
        _textoCaja.fontStyle = FontStyle.Normal;
        _textoCaja.color = new Color(0.94f, 0.54f, 0.29f);
        Colocar(_textoCaja.rectTransform, Vector2.zero, new Vector2(240f, 90f));
    }

    // Sobre la madera: cuántos clientes quedan, qué quiere el cliente, qué ofrece y cómo ha acabado
    private void ConstruirInformacion(Transform raiz)
    {
        // En el alféizar de la ventana
        _textoRestantes = CrearTexto("Restantes", raiz, "", _tamanoTexto - 10, TextAnchor.MiddleCenter);
        _textoRestantes.color = _colorTextoClaro;
        Colocar(_textoRestantes.rectTransform, new Vector2(-110f, -159f), new Vector2(380f, 36f));
        Contorno(_textoRestantes);

        // En la pared y el mostrador, entre la caja y los botones
        _textoQuiere = CrearTexto("Quiere", raiz, "", _tamanoTexto + 4, TextAnchor.MiddleCenter);
        _textoQuiere.color = _colorTextoClaro;
        _textoQuiere.fontStyle = FontStyle.Normal;
        Colocar(_textoQuiere.rectTransform, new Vector2(40f, -198f), new Vector2(700f, 56f));
        Contorno(_textoQuiere);

        _textoOfrece = CrearTexto("Ofrece", raiz, "", _tamanoTexto, TextAnchor.MiddleCenter);
        _textoOfrece.color = _colorOferta;
        Colocar(_textoOfrece.rectTransform, new Vector2(40f, -246f), new Vector2(700f, 50f));
        Contorno(_textoOfrece);

        _textoMercado = CrearTexto("Mercado", raiz, "", _tamanoTexto - 9, TextAnchor.MiddleCenter);
        _textoMercado.color = new Color(_colorTextoClaro.r, _colorTextoClaro.g, _colorTextoClaro.b, 0.8f);
        Colocar(_textoMercado.rectTransform, new Vector2(40f, -288f), new Vector2(700f, 36f));
        Contorno(_textoMercado);

        _textoResultado = CrearTexto("Resultado", raiz, "", _tamanoTexto + 2, TextAnchor.MiddleCenter);
        _textoResultado.fontStyle = FontStyle.Normal;
        Colocar(_textoResultado.rectTransform, new Vector2(40f, -328f), new Vector2(700f, 50f));
        Contorno(_textoResultado);
    }

    // Fila de abajo, sobre el mostrador: gasolina a la izquierda, decisiones en el centro, volver a la derecha
    private void ConstruirBotones(Transform raiz)
    {
        Vector2 tamano = new Vector2(340f, 80f);
        _botonAceptar = CrearBoton("BotonAceptar", raiz, "ACEPTAR", _colorAceptar, new Vector2(-360f, -450f), tamano, _mostrador.Aceptar, Arte("Boton_Verde"));
        _botonPedir = CrearBoton("BotonPedir", raiz, "PEDIR MÁS", _colorPedir, new Vector2(0f, -450f), tamano, ProponerPrecio, Arte("Boton_Ambar"));
        _botonRechazar = CrearBoton("BotonRechazar", raiz, "RECHAZAR", _colorRechazar, new Vector2(360f, -450f), tamano, _mostrador.Rechazar, Arte("Boton_Rojo"));

        CrearBoton("BotonVolver", raiz, "VOLVER A CONDUCIR", _colorBoton, new Vector2(735f, -450f), new Vector2(380f, 84f), Cerrar, Arte("Boton_Naranja"));

        _textoGasolina = CrearTexto("Gasolina", raiz, "", _tamanoTexto - 10, TextAnchor.MiddleCenter);
        _textoGasolina.color = _colorTextoClaro;
        Colocar(_textoGasolina.rectTransform, new Vector2(-745f, -385f), new Vector2(280f, 40f));
        Contorno(_textoGasolina);

        _botonGasolina = CrearBoton("BotonGasolina", raiz, "", _colorAceptar, new Vector2(-745f, -450f), new Vector2(290f, 70f), ComprarGasolina, Arte("Boton_Verde"));
        _etiquetaGasolina = _botonGasolina.GetComponentInChildren<Text>();
        _etiquetaGasolina.fontSize = _tamanoTexto - 8;
    }

    // Encima de "PEDIR MÁS": dos flechas y el precio que vas a pedir
    private void ConstruirSelector(Transform raiz)
    {
        Vector2 tamanoFlecha = new Vector2(70f, 56f);

        _botonMenos = CrearBoton("FlechaIzquierda", raiz, "<", _colorBoton, new Vector2(-170f, -385f), tamanoFlecha, () => CambiarPrecio(-1), Arte("Boton_Naranja"));
        _botonMas = CrearBoton("FlechaDerecha", raiz, ">", _colorBoton, new Vector2(170f, -385f), tamanoFlecha, () => CambiarPrecio(1), Arte("Boton_Naranja"));

        _textoSelector = CrearTexto("Selector", raiz, "", _tamanoTexto, TextAnchor.MiddleCenter);
        _textoSelector.color = _colorOferta;
        Colocar(_textoSelector.rectTransform, new Vector2(0f, -385f), new Vector2(240f, 56f));
        Contorno(_textoSelector);
    }

    private Button CrearBoton(string nombre, Transform padre, string texto, Color color, Vector2 posicion, Vector2 dimension, UnityEngine.Events.UnityAction accion, Sprite arte = null)
    {
        Image imagen = CrearImagen(nombre, padre, color);
        UsarSprite(imagen, arte);   // con arte, el botón usa el dibujo; sin arte, el color plano
        imagen.raycastTarget = true;   // el botón sí tiene que recibir el ratón
        Colocar(imagen.rectTransform, posicion, dimension);

        Button boton = imagen.gameObject.AddComponent<Button>();
        boton.targetGraphic = imagen;
        boton.onClick.AddListener(accion);

        // Desactivado: gris oscuro y opaco, en vez del semitransparente de Unity
        ColorBlock colores = boton.colors;
        colores.disabledColor = new Color(0.55f, 0.55f, 0.55f, 1f);
        boton.colors = colores;

        Text etiqueta = CrearTexto("Texto", imagen.transform, texto, _tamanoTexto - 4, TextAnchor.MiddleCenter);
        Colocar(etiqueta.rectTransform, Vector2.zero, dimension);
        return boton;
    }

    // Un contorno oscuro alrededor del texto, para que se lea sobre madera y colores variados
    private void Contorno(Text texto)
    {
        Outline contorno = texto.gameObject.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.85f);
        contorno.effectDistance = new Vector2(2f, -2f);
    }

    // ---------- Arte ----------

    // Carga un sprite de Assets/Resources/UI_Tienda. Devuelve null si no existe: entonces se ve la versión de color plano
    private Sprite Arte(string nombre)
    {
        return Resources.Load<Sprite>(CarpetaArte + nombre);
    }

    // El retrato de un tipo de cliente: Cliente_<Nombre>, sin tildes ni espacios (Tacaño -> Cliente_Tacano)
    private Sprite SpriteCliente(string nombreTipo)
    {
        string clave = nombreTipo.Replace('ñ', 'n').Replace('Ñ', 'N').Replace(" ", "");

        if (!_spritesCliente.TryGetValue(clave, out Sprite sprite))
        {
            sprite = Arte("Cliente_" + clave);
            _spritesCliente[clave] = sprite;   // también se guarda si es null, para no buscarlo cada vez
        }
        return sprite;
    }

    // Pone el dibujo en una imagen. El color pasa a blanco para no teñirlo
    private void UsarSprite(Image imagen, Sprite sprite)
    {
        if (sprite == null) return;
        imagen.sprite = sprite;
        imagen.color = Color.white;
    }

    // Igual, pero estirando solo el centro: el borde conserva su grosor. bordePantalla = grosor del borde en pantalla
    private void UsarSliced(Image imagen, Sprite sprite, float bordePantalla)
    {
        if (sprite == null) return;

        imagen.sprite = sprite;
        imagen.color = Color.white;
        imagen.type = Image.Type.Sliced;
        imagen.fillCenter = true;

        float bordeDibujo = Mathf.Max(sprite.border.x, 1f);
        imagen.pixelsPerUnitMultiplier = Mathf.Max(1f, bordeDibujo / bordePantalla);
    }

    // Centro de la pantalla como referencia: posición y tamaño en píxeles de 1920x1080
    private void Colocar(RectTransform rect, Vector2 posicion, Vector2 dimension)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicion;
        rect.sizeDelta = dimension;
    }

    private Image CrearImagen(string nombre, Transform padre, Color color, Sprite sprite = null)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(padre, false);
        Image imagen = objeto.GetComponent<Image>();
        imagen.color = color;
        imagen.sprite = sprite;
        imagen.raycastTarget = false;
        return imagen;
    }

    private Text CrearTexto(string nombre, Transform padre, string contenido, int tamano, TextAnchor alineacion)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Text));
        objeto.transform.SetParent(padre, false);
        Text texto = objeto.GetComponent<Text>();
        texto.font = _fuente;
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.color = Color.white;
        texto.text = contenido;
        texto.raycastTarget = false;
        // Anton es muy alta: si la línea no cabe en la altura de la caja, Unity esconde el texto entero.
        // Con Overflow se dibuja siempre, aunque se salga un poco de la caja
        texto.verticalOverflow = VerticalWrapMode.Overflow;
        return texto;
    }

    // Un círculo blanco dibujado por código: así no hace falta ningún sprite para los
    // marcadores de cabeza y bocadillo, y funciona igual en la build
    private Sprite CrearSpriteCirculo(int tamano)
    {
        Texture2D textura = new Texture2D(tamano, tamano, TextureFormat.RGBA32, false);
        textura.filterMode = FilterMode.Bilinear;

        float radio = tamano * 0.5f;
        Color32[] pixeles = new Color32[tamano * tamano];

        for (int y = 0; y < tamano; y++)
        {
            for (int x = 0; x < tamano; x++)
            {
                float dx = x + 0.5f - radio;
                float dy = y + 0.5f - radio;
                float distancia = Mathf.Sqrt(dx * dx + dy * dy);

                // 1 dentro del círculo, 0 fuera, y un píxel de borde suave
                float alfa = Mathf.Clamp01(radio - distancia);
                pixeles[y * tamano + x] = new Color(1f, 1f, 1f, alfa);
            }
        }

        textura.SetPixels32(pixeles);
        textura.Apply();
        return Sprite.Create(textura, new Rect(0f, 0f, tamano, tamano), new Vector2(0.5f, 0.5f), 100f);
    }
}