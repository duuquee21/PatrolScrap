using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Pantalla de tienda, sin recuadros y sobre el mundo en vivo (estilo en UiMinima).
//   arriba:            stock a la izquierda, clientes que quedan en el centro, dinero a la derecha
//   abajo izquierda:   el cliente, lo que dice, el precio y las acciones; debajo, la gasolina
//   abajo derecha:     coche en el taller (si has remolcado alguno) y volver a conducir
public class TiendaModo : MonoBehaviour
{
    [Header("Referencias (si se dejan vacías, se buscan solas)")]
    [SerializeField] private TiendaDestino _tienda;
    [SerializeField] private Cartera _cartera;
    [SerializeField] private GasolinaCoche _gasolina;
    [SerializeField] private Mostrador _mostrador;

    [Header("Gasolina")]
    [SerializeField, Min(1)] private int _precioDepositoLleno = 40;   // $ que cuesta llenar el depósito desde vacío

    [Header("Cámara (se coloca sola delante del puesto)")]
    [SerializeField] private float _distanciaCamara = 15f;      // m delante del puesto
    [SerializeField] private float _alturaCamara = 4.5f;        // m: elevada, para que el coche aparcado no la tape
    [SerializeField] private float _alturaMirada = 1.6f;        // m: altura a la que mira. Más baja = el puesto sale más arriba
    [SerializeField] private float _puestoALaDerecha = 2.2f;    // m que se aparta el puesto hacia la derecha de la imagen
    [SerializeField, Range(15f, 80f)] private float _fovCamara = 35f;
    [SerializeField] private Color _colorDegradado = new Color(0.07f, 0.05f, 0.04f, 0.8f);   // oscurece detrás de los textos

    [Header("Tiempos")]
    [SerializeField] private float _velocidadFundido = 3f;       // alfa por segundo
    [SerializeField] private float _pausaEntreClientes = 0.9f;   // s mostrando el resultado

    private const float Margen = 48f;         // igual que el HUD de conducción
    private const float AlturaFila = 34f;
    private const float XTrato = 430f;        // columna del trato, a la derecha del retrato
    private const float AnchoLineaGas = 280f;
    private const float EsperaTrasPedir = 0.3f;   // s: evita vender sin querer con un doble clic en "pedir"

    private readonly Dictionary<string, Sprite> _spritesCliente = new Dictionary<string, Sprite>();
    private CanvasGroup _grupo;
    private Image _telon;   // negro, por encima de todo: para cambiar de cámara sin que se vea

    // Dinero y stock
    private Text _textoDinero;
    private RectTransform _contenedorFilas;

    // Cliente
    private GameObject _grupoCliente;
    private Image _imagenCliente;
    private Color _colorRetrato = Color.white;
    private Vector2 _posRetrato;
    private Text _textoTipo;
    private Text _textoFrase;
    private Coroutine _efectoRetrato;

    // Trato
    private int _precioElegido;          // lo que marca el selector, por unidad
    private Peticion _peticion;
    private bool _hayTrato;              // hay un cliente esperando respuesta
    private float _ignorarHasta;
    private Text _textoRestantes;
    private Text _textoQuiere;
    private Text _textoPrecio;
    private Text _textoDetalle;
    private Text _textoResultado;
    private Text _textoSinClientes;
    private Button _botonMenos;
    private Button _botonMas;
    private GameObject _acciones;
    private Text _etiquetaPrincipal;     // "vender por 36 $" o "pedir 13 $"

    // Gasolina
    private Image _lineaGasolina;
    private Image _iconoGasolina;
    private Text _textoGasolina;
    private Button _botonGasolina;
    private Text _etiquetaGasolina;

    // Taller: el coche remolcado que espera piezas
    private EncargosTaller _taller;
    private GameObject _grupoTaller;
    private Text _textoTaller;
    private Button _botonTaller;
    private Text _etiquetaTaller;

    // Lo que se apaga mientras la tienda está abierta
    private Camera _camara;
    private Camera _camaraPrincipal;
    private HudConduccion _hud;
    private readonly List<Canvas> _lienzosOcultos = new List<Canvas>();
    private Canvas _lienzoFinSalida;

    private Coroutine _pendiente;
    private Coroutine _desvelando;
    private bool _abierta;
    private bool _listo;
    private bool _textosRefrescados;

    private void Awake()
    {
        if (_tienda == null) _tienda = FindFirstObjectByType<TiendaDestino>();
        if (_cartera == null) _cartera = FindFirstObjectByType<Cartera>();
        if (_gasolina == null) _gasolina = FindFirstObjectByType<GasolinaCoche>();
        if (_mostrador == null) _mostrador = GetComponent<Mostrador>();
        if (_mostrador == null) _mostrador = gameObject.AddComponent<Mostrador>();
        _taller = FindFirstObjectByType<EncargosTaller>();   // solo existe si hay sitios de interés en la escena

        if (_tienda == null || _cartera == null || _gasolina == null)
        {
            Debug.LogError("TiendaModo: falta la TiendaDestino, la Cartera o la GasolinaCoche en la escena.", this);
            enabled = false;
            return;
        }

        AsegurarEventSystem();
        CrearCamara();
        ConstruirInterfaz();
        _grupo.alpha = 0f;
        _grupo.blocksRaycasts = false;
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
        if (_taller != null) _taller.Cambiado += ActualizarTaller;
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
        if (_taller != null) _taller.Cambiado -= ActualizarTaller;
    }

    // ---------- Abrir y cerrar ----------

    // SalidaManager lo usa con: yield return modoTienda.Abrir();
    // El código se queda esperando aquí hasta que el jugador cierre la tienda
    public IEnumerator Abrir()
    {
        if (_desvelando != null)
        {
            StopCoroutine(_desvelando);
            TerminarDesvelar();
        }

        _abierta = true;
        RefrescarTextos();
        Redibujar();
        AlCambiarDinero(_cartera.Dinero, 0);
        LimpiarMostrador();

        // A negro, cambio de cámara y se abre. Los botones no responden hasta que se ve la tienda
        PonerTelon(1f);
        yield return Fundir(a => _grupo.alpha = a, _grupo.alpha, 1f);
        CambiarAlPuesto();
        yield return Fundir(PonerTelon, 1f, 0f);
        _grupo.blocksRaycasts = true;

        _mostrador.Empezar();

        while (_abierta) yield return null;

        _grupo.blocksRaycasts = false;
        if (_pendiente != null)
        {
            StopCoroutine(_pendiente);
            _pendiente = null;
        }

        yield return Fundir(PonerTelon, 0f, 1f);
        VolverAlCoche();

        // La salida se reinicia ya, detrás del negro, y el negro se retira por su cuenta
        _desvelando = StartCoroutine(Desvelar());
    }

    private void Cerrar()
    {
        _abierta = false;
    }

    private IEnumerator Desvelar()
    {
        yield return null;   // un fotograma, para que el coche y la cámara ya estén en su sitio
        yield return Fundir(a => _grupo.alpha = a, 1f, 0f);
        yield return new WaitForSecondsRealtime(0.5f);   // lo que tarda en apagarse, oculto, el resumen de fin de salida
        TerminarDesvelar();
    }

    private void TerminarDesvelar()
    {
        _desvelando = null;
        if (_lienzoFinSalida != null) _lienzoFinSalida.enabled = true;
    }

    private IEnumerator Fundir(System.Action<float> poner, float desde, float hasta)
    {
        float alfa = desde;
        while (!Mathf.Approximately(alfa, hasta))
        {
            alfa = Mathf.MoveTowards(alfa, hasta, _velocidadFundido * Time.unscaledDeltaTime);
            poner(alfa);
            yield return null;
        }
        poner(hasta);
    }

    private void PonerTelon(float alfa)
    {
        _telon.color = new Color(0f, 0f, 0f, alfa);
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

    // ---------- Cámara y HUD de conducción ----------

    private void CrearCamara()
    {
        GameObject objeto = new GameObject("CamaraTienda");
        objeto.transform.SetParent(transform, false);
        _camara = objeto.AddComponent<Camera>();
        _camara.enabled = false;
    }

    private void CambiarAlPuesto()
    {
        _camaraPrincipal = Camera.main;
        if (_camaraPrincipal != null)
        {
            // Mismo cielo, mismas capas y mismos efectos que al conducir
            _camara.CopyFrom(_camaraPrincipal);
            UniversalAdditionalCameraData origen = _camaraPrincipal.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData datos = _camara.GetUniversalAdditionalCameraData();
            datos.renderPostProcessing = origen.renderPostProcessing;
            datos.antialiasing = origen.antialiasing;
            datos.antialiasingQuality = origen.antialiasingQuality;
            datos.volumeLayerMask = origen.volumeLayerMask;
        }

        ColocarCamara();
        _camara.enabled = true;
        if (_camaraPrincipal != null) _camaraPrincipal.enabled = false;

        // El HUD se apaga entero: si no, F3 crearía otro lienzo encima de la tienda
        _hud = FindFirstObjectByType<HudConduccion>();
        OcultarLienzos(_hud);
        if (_hud != null) _hud.enabled = false;
        OcultarLienzos(FindFirstObjectByType<DineroUI>());

        PantallaFinSalida fin = FindFirstObjectByType<PantallaFinSalida>();
        Transform lienzoFin = fin != null ? fin.transform.Find("CanvasFinSalida") : null;
        _lienzoFinSalida = lienzoFin != null ? lienzoFin.GetComponent<Canvas>() : null;
        if (_lienzoFinSalida != null)
        {
            _lienzosOcultos.Remove(_lienzoFinSalida);   // este vuelve más tarde, en TerminarDesvelar
            _lienzoFinSalida.enabled = false;
        }
    }

    private void VolverAlCoche()
    {
        if (_camaraPrincipal != null) _camaraPrincipal.enabled = true;
        _camara.enabled = false;

        if (_hud != null) _hud.enabled = true;
        foreach (Canvas lienzo in _lienzosOcultos)
        {
            if (lienzo != null) lienzo.enabled = true;
        }
        _lienzosOcultos.Clear();
    }

    private void OcultarLienzos(Component origen)
    {
        if (origen == null) return;
        foreach (Canvas lienzo in origen.GetComponentsInChildren<Canvas>())
        {
            if (!lienzo.enabled) continue;
            lienzo.enabled = false;
            _lienzosOcultos.Add(lienzo);
        }
    }

    // Delante del puesto, algo elevada y mirando un poco a su izquierda, para dejar sitio al cliente
    private void ColocarCamara()
    {
        Vector3 frente = Vector3.ProjectOnPlane(_tienda.transform.forward, Vector3.up).normalized;
        Vector3 derechaImagen = Vector3.Cross(Vector3.up, -frente);   // la cámara mira hacia -frente
        Vector3 centro = _tienda.transform.position - derechaImagen * _puestoALaDerecha;

        Vector3 posicion = centro + frente * _distanciaCamara + Vector3.up * _alturaCamara;
        Vector3 mirada = centro + Vector3.up * _alturaMirada;

        _camara.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(mirada - posicion, Vector3.up));
        _camara.fieldOfView = _fovCamara;
    }

    // Con el juego en marcha y la tienda abierta, los cambios del Inspector se ven al momento
    private void OnValidate()
    {
        if (Application.isPlaying && _camara != null && _camara.enabled) ColocarCamara();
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

    // Se llama al abrir y cada vez que cambia el dinero o la gasolina
    private void ActualizarGasolina()
    {
        float nivel = _gasolina.Nivel01;

        // Mismos colores que bajo el velocímetro
        Color color = _gasolina.EnReserva
            ? UiMinima.Rojo
            : Color.Lerp(UiMinima.Ambar, UiMinima.Claro, Mathf.InverseLerp(0.2f, 0.5f, nivel));
        _lineaGasolina.rectTransform.anchorMax = new Vector2(nivel, 1f);
        _lineaGasolina.color = color;
        _iconoGasolina.color = color;
        _textoGasolina.text = Mathf.CeilToInt(nivel * 100f) + "%";

        float falta = _gasolina.Capacidad - _gasolina.Actual;
        int unidades = UnidadesComprables();
        _botonGasolina.interactable = unidades > 0;

        if (falta < 0.5f) _etiquetaGasolina.text = "depósito lleno";
        else if (unidades <= 0) _etiquetaGasolina.text = "sin dinero para gasolina";
        else if (unidades < Mathf.CeilToInt(falta)) _etiquetaGasolina.text = "echar " + Mathf.RoundToInt(100f * unidades / _gasolina.Capacidad) + "%  -" + Coste(unidades) + UiMinima.Moneda;
        else _etiquetaGasolina.text = "llenar  -" + Coste(unidades) + UiMinima.Moneda;
    }

    private void ComprarGasolina()
    {
        int unidades = UnidadesComprables();
        if (unidades <= 0) return;

        bool lleno = unidades >= _gasolina.Capacidad - _gasolina.Actual;
        if (_cartera.TryPagar(Coste(unidades)))
        {
            if (lleno) _gasolina.RellenarTodo();   // al 100 %, sin decimales que se queden por el camino
            else _gasolina.Rellenar(unidades);
            ActualizarGasolina();
        }
    }

    // ---------- Taller ----------

    // Se llama al abrir, al cambiar el stock y al entrar o salir un coche del taller
    private void ActualizarTaller()
    {
        bool hay = _taller != null && _taller.HayEncargo;
        _grupoTaller.SetActive(hay);
        if (!hay) return;

        bool puede = _taller.PuedeArreglar();
        _textoTaller.text = _taller.Detalle();
        _textoTaller.color = puede ? UiMinima.Verde : UiMinima.Claro;
        _botonTaller.interactable = puede;
        _etiquetaTaller.text = puede ? "arreglar por " + _taller.Pago() + UiMinima.Moneda : "te faltan piezas  ·  " + _taller.Pago() + UiMinima.Moneda;
    }

    private void ArreglarCoche()
    {
        if (_taller == null || !_taller.PuedeArreglar()) return;
        _taller.Arreglar();

        // Si has gastado lo que quería el cliente, pide otra cosa (no cuenta como cliente perdido)
        if (_hayTrato && _tienda.Cantidad(_peticion.Material) < _peticion.Cantidad) _mostrador.Siguiente();
    }

    // ---------- Trato ----------

    private void LimpiarMostrador()
    {
        _hayTrato = false;
        _grupoCliente.SetActive(false);
        _textoRestantes.text = "";
        _textoSinClientes.text = "";
    }

    private void AlLlegarCliente(Peticion p)
    {
        // Si no hay retrato para ese tipo, un círculo de su color
        Sprite retrato = SpriteCliente(p.Perfil.Nombre);
        _imagenCliente.sprite = retrato != null ? retrato : HudSprites.Disco;
        _colorRetrato = retrato != null ? Color.white : p.Perfil.Color;

        _textoTipo.text = p.Perfil.Nombre.ToLower();
        _textoFrase.text = "\"" + p.Frase + "\"";
        _textoQuiere.text = p.Material.Nombre.ToLower() + "  x" + p.Cantidad;
        _textoRestantes.text = _mostrador.ClientesRestantes > 1
            ? "quedan " + _mostrador.ClientesRestantes + " clientes"
            : "último cliente";
        _textoSinClientes.text = "";
        _grupoCliente.SetActive(true);

        if (_efectoRetrato != null) { StopCoroutine(_efectoRetrato); _efectoRetrato = null; }
        RestaurarRetrato();

        _hayTrato = true;
        PonerOferta(p);
    }

    // El cliente ha aceptado pagar más: el selector se queda en ese precio y la acción vuelve a ser vender
    private void AlCambiarPrecio(Peticion p)
    {
        PonerOferta(p);
    }

    private void PonerOferta(Peticion p)
    {
        _peticion = p;
        _precioElegido = p.PrecioUnidad;
        RefrescarTrato();
    }

    // Las flechas: suben o bajan el precio un paso, sin salirse de lo que permite el mostrador
    private void CambiarPrecio(int direccion)
    {
        if (!_hayTrato) return;
        int nuevo = _precioElegido + direccion * _mostrador.PasoPrecio;
        _precioElegido = Mathf.Clamp(nuevo, _mostrador.PrecioMinimo, _mostrador.PrecioMaximo);
        RefrescarTrato();
    }

    private void RefrescarTrato()
    {
        bool pideMas = _hayTrato && _precioElegido > _peticion.PrecioUnidad;

        _textoPrecio.text = _precioElegido + UiMinima.Moneda;
        _textoPrecio.color = pideMas ? UiMinima.Ambar : UiMinima.Claro;
        _textoDetalle.text = "ofrece " + _peticion.PrecioUnidad + UiMinima.Moneda
                             + "  ·  habitual " + _peticion.Material.ValorBase + UiMinima.Moneda;
        _etiquetaPrincipal.text = pideMas
            ? "pedir " + _precioElegido + UiMinima.Moneda
            : "vender por " + _peticion.Total + UiMinima.Moneda;

        _botonMenos.interactable = pideMas;
        _botonMas.interactable = _hayTrato && _precioElegido < _mostrador.PrecioMaximo;
        _acciones.SetActive(_hayTrato);
        if (_hayTrato) _textoResultado.text = "";
    }

    // Un solo botón: si el precio es el que ofrece, vende; si es más alto, se lo pide
    private void AccionPrincipal()
    {
        if (!_hayTrato || Time.unscaledTime < _ignorarHasta) return;

        if (_precioElegido > _peticion.PrecioUnidad)
        {
            _ignorarHasta = Time.unscaledTime + EsperaTrasPedir;
            _mostrador.Proponer(_precioElegido);
        }
        else
        {
            _mostrador.Aceptar();
        }
    }

    private void AlAtender(ResultadoAtencion resultado, int dinero)
    {
        _hayTrato = false;
        RefrescarTrato();

        switch (resultado)
        {
            case ResultadoAtencion.Vendido:
                _textoResultado.text = "vendido  +" + dinero + UiMinima.Moneda;
                _textoResultado.color = UiMinima.Verde;
                break;
            case ResultadoAtencion.SeMarcha:
                _textoResultado.text = "se ha marchado, te has pasado";
                _textoResultado.color = UiMinima.Rojo;
                break;
            default:
                _textoResultado.text = "rechazado";
                _textoResultado.color = UiMinima.Tenue;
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
        _textoSinClientes.text = _mostrador.ClientesRestantes > 0
            ? "no te queda nada que vender"
            : "no quedan más clientes por hoy";
    }

    // ---------- Retrato ----------

    // El cliente reacciona a tu propuesta: cambia lo que dice y se mueve un poco
    private void AlReaccionarCliente(ReaccionCliente reaccion, string frase)
    {
        if (!string.IsNullOrEmpty(frase)) _textoFrase.text = "\"" + frase + "\"";

        if (_efectoRetrato != null) StopCoroutine(_efectoRetrato);
        RestaurarRetrato();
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
                    _imagenCliente.color = Color.Lerp(new Color(1f, 0.45f, 0.4f), _colorRetrato, k);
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
        _imagenCliente.color = _colorRetrato;
    }

    // El retrato de un tipo de cliente: Resources/UI_Tienda/Cliente_<Nombre>, sin tildes ni espacios (Tacaño -> Cliente_Tacano)
    private Sprite SpriteCliente(string nombreTipo)
    {
        string clave = nombreTipo.Replace('ñ', 'n').Replace('Ñ', 'N').Replace(" ", "");

        if (!_spritesCliente.TryGetValue(clave, out Sprite sprite))
        {
            sprite = Resources.Load<Sprite>("UI_Tienda/Cliente_" + clave);
            _spritesCliente[clave] = sprite;   // también se guarda si es null, para no buscarlo cada vez
        }
        return sprite;
    }

    // ---------- Dinero y stock ----------

    // Se llama cada vez que cambia el dinero (y al abrir la tienda)
    private void AlCambiarDinero(int total, int cambio)
    {
        _textoDinero.text = total + UiMinima.Moneda;
        ActualizarGasolina();   // el botón de gasolina depende del dinero
    }

    // Se llama al abrir la tienda y cada vez que cambia el stock
    private void Redibujar()
    {
        for (int i = _contenedorFilas.childCount - 1; i >= 0; i--)
            Destroy(_contenedorFilas.GetChild(i).gameObject);

        // Una fila por material con unidades, sumando lo que vale todo
        int fila = 0;
        int total = 0;
        foreach (KeyValuePair<MaterialChatarra, int> par in _tienda.Stock)
        {
            if (par.Value <= 0) continue;
            int valor = par.Key.ValorBase * par.Value;
            CrearFila(fila++, par.Key.Nombre.ToLower(), "x" + par.Value, valor, UiMinima.Claro);
            total += valor;
        }

        ActualizarTaller();   // lo que se puede arreglar depende del stock

        if (fila == 0) CrearTextoFila("Vacio", "vacío", 0f, 300f, 0f, TextAnchor.MiddleLeft, UiMinima.Claro);
        else CrearFila(fila, "total", "", total, UiMinima.Ambar);
    }

    private void CrearFila(int indice, string nombre, string cantidad, int valor, Color color)
    {
        float y = -indice * AlturaFila;
        CrearTextoFila("Nombre", nombre, 0f, 130f, y, TextAnchor.MiddleLeft, color);
        CrearTextoFila("Cantidad", cantidad, 130f, 60f, y, TextAnchor.MiddleLeft, color);
        CrearTextoFila("Valor", valor + UiMinima.Moneda, 190f, 100f, y, TextAnchor.MiddleRight, color);
    }

    private void CrearTextoFila(string nombre, string contenido, float x, float ancho, float y, TextAnchor alineacion, Color color)
    {
        Text texto = UiMinima.CrearTexto(nombre, _contenedorFilas, contenido, 26, alineacion, color, UiMinima.Fina);
        UiMinima.Fijar(texto, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(ancho, AlturaFila));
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

    private static readonly Vector2 ArribaIzq = new Vector2(0f, 1f);
    private static readonly Vector2 ArribaCentro = new Vector2(0.5f, 1f);
    private static readonly Vector2 ArribaDer = new Vector2(1f, 1f);
    private static readonly Vector2 AbajoIzq = new Vector2(0f, 0f);
    private static readonly Vector2 AbajoDer = new Vector2(1f, 0f);

    // Posiciones en píxeles de una pantalla de 1920x1080, medidas desde la esquina a la que va anclado cada elemento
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
        // Expand: siempre hay al menos 1920x1080 de sitio, sea cual sea la forma de la pantalla
        escalador.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        _grupo = objetoCanvas.GetComponent<CanvasGroup>();
        Transform raiz = objetoCanvas.transform;

        ConstruirDegradados(raiz);
        ConstruirCabecera(raiz);
        ConstruirCliente(raiz);
        ConstruirTrato(_grupoCliente.transform);
        ConstruirGasolina(raiz);
        ConstruirTaller(raiz);

        _textoSinClientes = UiMinima.CrearTexto("SinClientes", raiz, "", 34, TextAnchor.LowerLeft, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoSinClientes, AbajoIzq, new Vector2(Margen, 130f), new Vector2(800f, 50f));

        Button volver = UiMinima.CrearBoton("BotonVolver", raiz, "volver a conducir", 32, TextAnchor.MiddleRight, Cerrar);
        UiMinima.Fijar(volver, AbajoDer, new Vector2(-Margen, 32f), Vector2.zero);
        UiMinima.AjustarAlTexto(volver);

        _telon = UiMinima.CrearImagen("Telon", raiz, Color.black);
        UiMinima.Estirar(_telon);
    }

    // Oscurecen el mundo solo donde hay texto
    private void ConstruirDegradados(Transform raiz)
    {
        Image abajo = UiMinima.CrearImagen("DegradadoAbajo", raiz, _colorDegradado, UiMinima.DegradadoAbajo);
        RectTransform r = abajo.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = new Vector2(1f, 0.62f);
        r.offsetMin = r.offsetMax = Vector2.zero;

        Color suave = _colorDegradado;
        suave.a *= 0.7f;
        Image izquierda = UiMinima.CrearImagen("DegradadoIzquierda", raiz, suave, UiMinima.DegradadoIzquierda);
        r = izquierda.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = new Vector2(0.42f, 1f);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private void ConstruirCabecera(Transform raiz)
    {
        Text titulo = UiMinima.CrearTexto("TituloStock", raiz, "stock", 22, TextAnchor.MiddleLeft, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(titulo, ArribaIzq, new Vector2(Margen, -34f), new Vector2(290f, 30f));

        _contenedorFilas = new GameObject("Filas", typeof(RectTransform)).GetComponent<RectTransform>();
        _contenedorFilas.SetParent(raiz, false);
        UiMinima.Fijar(_contenedorFilas, ArribaIzq, new Vector2(Margen, -68f), new Vector2(290f, 400f));

        _textoRestantes = UiMinima.CrearTexto("Restantes", raiz, "", 24, TextAnchor.MiddleCenter, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(_textoRestantes, ArribaCentro, new Vector2(0f, -34f), new Vector2(400f, 64f));

        // En el mismo sitio y tamaño que al conducir
        _textoDinero = UiMinima.CrearTexto("Dinero", raiz, "", 34, TextAnchor.MiddleRight, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoDinero, ArribaDer, new Vector2(-Margen, -34f), new Vector2(260f, 64f));
    }

    private void ConstruirCliente(Transform raiz)
    {
        // Todo lo del cliente y su trato va en un grupo para mostrarlo y ocultarlo de golpe
        _grupoCliente = new GameObject("Cliente", typeof(RectTransform));
        _grupoCliente.transform.SetParent(raiz, false);
        UiMinima.Estirar(_grupoCliente.transform);

        _imagenCliente = UiMinima.CrearImagen("Retrato", _grupoCliente.transform, Color.white);
        _imagenCliente.preserveAspect = true;
        UiMinima.Fijar(_imagenCliente, AbajoIzq, Vector2.zero, new Vector2(320f, 360f));
        _imagenCliente.rectTransform.pivot = new Vector2(0.5f, 0.5f);   // gira y crece desde el centro
        _posRetrato = new Vector2(Margen + 175f, 360f);
        _imagenCliente.rectTransform.anchoredPosition = _posRetrato;

        _textoTipo = UiMinima.CrearTexto("Tipo", _grupoCliente.transform, "", 24, TextAnchor.MiddleCenter, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(_textoTipo, AbajoIzq, new Vector2(Margen + 15f, 134f), new Vector2(320f, 34f));
    }

    // A la derecha del retrato: lo que dice, lo que quiere, el precio y las acciones
    private void ConstruirTrato(Transform raiz)
    {
        _textoFrase = UiMinima.CrearTexto("Frase", raiz, "", 30, TextAnchor.LowerLeft, UiMinima.Claro, UiMinima.Fina);
        _textoFrase.horizontalOverflow = HorizontalWrapMode.Wrap;   // las frases largas pasan a otra línea, hacia arriba
        UiMinima.Fijar(_textoFrase, AbajoIzq, new Vector2(XTrato, 440f), new Vector2(760f, 90f));

        _textoQuiere = UiMinima.CrearTexto("Quiere", raiz, "", 44, TextAnchor.MiddleLeft, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoQuiere, AbajoIzq, new Vector2(XTrato, 366f), new Vector2(600f, 60f));

        // Selector: las flechas no se mueven aunque cambie el número de cifras
        _botonMenos = UiMinima.CrearBoton("Menos", raiz, "‹", 64, TextAnchor.MiddleCenter, () => CambiarPrecio(-1));
        UiMinima.Fijar(_botonMenos, AbajoIzq, new Vector2(XTrato - 14f, 262f), new Vector2(56f, 84f));

        _textoPrecio = UiMinima.CrearTexto("Precio", raiz, "", 64, TextAnchor.MiddleCenter, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoPrecio, AbajoIzq, new Vector2(XTrato + 42f, 262f), new Vector2(220f, 84f));

        _botonMas = UiMinima.CrearBoton("Mas", raiz, "›", 64, TextAnchor.MiddleCenter, () => CambiarPrecio(1));
        UiMinima.Fijar(_botonMas, AbajoIzq, new Vector2(XTrato + 262f, 262f), new Vector2(56f, 84f));

        _textoDetalle = UiMinima.CrearTexto("Detalle", raiz, "", 24, TextAnchor.MiddleLeft, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(_textoDetalle, AbajoIzq, new Vector2(XTrato + 344f, 262f), new Vector2(500f, 84f));

        // Acciones en fila: "rechazar" se coloca según lo que ocupe la principal
        _acciones = new GameObject("Acciones", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        _acciones.transform.SetParent(raiz, false);
        UiMinima.Fijar(_acciones.transform, AbajoIzq, new Vector2(XTrato, 186f), new Vector2(900f, 50f));

        HorizontalLayoutGroup fila = _acciones.GetComponent<HorizontalLayoutGroup>();
        fila.spacing = 64f;
        fila.childAlignment = TextAnchor.MiddleLeft;
        fila.childControlWidth = fila.childControlHeight = true;
        fila.childForceExpandWidth = fila.childForceExpandHeight = false;

        Button principal = UiMinima.CrearBoton("Principal", _acciones.transform, "", 34, TextAnchor.MiddleLeft, AccionPrincipal);
        _etiquetaPrincipal = principal.GetComponent<Text>();
        UiMinima.Subrayar(principal);

        UiMinima.CrearBoton("Rechazar", _acciones.transform, "rechazar", 34, TextAnchor.MiddleLeft, _mostrador.Rechazar);

        // El resultado sale donde estaban las acciones
        _textoResultado = UiMinima.CrearTexto("Resultado", raiz, "", 34, TextAnchor.MiddleLeft, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoResultado, AbajoIzq, new Vector2(XTrato, 186f), new Vector2(900f, 50f));
    }

    private void ConstruirTaller(Transform raiz)
    {
        _grupoTaller = new GameObject("Taller", typeof(RectTransform));
        _grupoTaller.transform.SetParent(raiz, false);
        UiMinima.Estirar(_grupoTaller.transform);

        Text titulo = UiMinima.CrearTexto("Titulo", _grupoTaller.transform, "en el taller", 22, TextAnchor.MiddleRight, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(titulo, AbajoDer, new Vector2(-Margen, 222f), new Vector2(400f, 30f));

        _textoTaller = UiMinima.CrearTexto("Piezas", _grupoTaller.transform, "", 28, TextAnchor.MiddleRight, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_textoTaller, AbajoDer, new Vector2(-Margen, 178f), new Vector2(600f, 40f));

        _botonTaller = UiMinima.CrearBoton("BotonArreglar", _grupoTaller.transform, "", 30, TextAnchor.MiddleRight, ArreglarCoche);
        _etiquetaTaller = _botonTaller.GetComponent<Text>();
        UiMinima.Fijar(_botonTaller, AbajoDer, new Vector2(-Margen, 126f), Vector2.zero);
        UiMinima.AjustarAlTexto(_botonTaller);
        _grupoTaller.SetActive(false);
    }

    // Mismo surtidor y misma línea que bajo el velocímetro
    private void ConstruirGasolina(Transform raiz)
    {
        Image fondo = UiMinima.CrearImagen("LineaGasolina", raiz, new Color(1f, 1f, 1f, 0.18f));
        UiMinima.Fijar(fondo, AbajoIzq, new Vector2(Margen, 36f), new Vector2(AnchoLineaGas, 5f));
        _lineaGasolina = UiMinima.CrearImagen("Relleno", fondo.transform, UiMinima.Claro);
        UiMinima.Estirar(_lineaGasolina);

        _iconoGasolina = UiMinima.CrearImagen("IconoGasolina", raiz, UiMinima.Claro, HudSprites.Surtidor);
        UiMinima.Fijar(_iconoGasolina, AbajoIzq, new Vector2(Margen, 47f), new Vector2(28f, 28f));

        _textoGasolina = UiMinima.CrearTexto("Porcentaje", raiz, "", 20, TextAnchor.MiddleLeft, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(_textoGasolina, AbajoIzq, new Vector2(Margen + 36f, 47f), new Vector2(80f, 28f));

        _botonGasolina = UiMinima.CrearBoton("BotonGasolina", raiz, "", 26, TextAnchor.MiddleLeft, ComprarGasolina);
        _etiquetaGasolina = _botonGasolina.GetComponent<Text>();
        UiMinima.Fijar(_botonGasolina, AbajoIzq, new Vector2(Margen + AnchoLineaGas + 28f, 32f), Vector2.zero);
        UiMinima.AjustarAlTexto(_botonGasolina);
    }
}
