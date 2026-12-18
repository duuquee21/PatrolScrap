using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum MotivoFin { SinGasolina }

public struct ResumenSalida
{
    public MotivoFin Motivo;
    public int PiezasPerdidas;
    public float FraccionPerdida;
    public List<KeyValuePair<MaterialChatarra, int>> EnMaletero;   // lo que te queda tras la grúa
}

// El viaje, sin pantallas de por medio:
//   - Una salida empieza al alejarte de la base (NuevaSalida) y acaba al volver a entrar en su aro (Llegada).
//     En la base el coche sigue libre: TiendaModo saca los botones de vender y repostar al pararte.
//   - Quedarse sin gasolina sí es un final: pierdes parte del maletero, resumen (PantallaFinSalida) y la grúa
//     te deja en la base (Rescatado), con lo que te quede para venderlo.
public class SalidaManager : MonoBehaviour
{
    [Header("Referencias (si se dejan vacías, se buscan solas)")]
    [SerializeField] private Rigidbody _coche;              // Patrol
    [SerializeField] private CamaraSprung _camara;          // Main Camera

    [Header("Salida")]
    [SerializeField] private float _distanciaParaContarSalida = 40f;   // m desde la base: a partir de aquí empieza el viaje

    [Header("Sin gasolina")]
    [SerializeField] private float _velocidadParada = 1.5f;     // m/s: por debajo se considera parado
    [SerializeField] private float _esperaMaxima = 6f;          // s: tope esperando a que se pare
    [SerializeField] private float _pausaTrasParar = 1.2f;      // s de respiro antes del resumen
    [SerializeField, Range(0f, 1f)] private float _fraccionPerdida = 0.4f;
    [SerializeField] private float _gasolinaMinima = 20f;       // gasolina gratis con la que te deja la grúa
    [SerializeField] private float _duracionPantalla = 4f;      // s con el resumen en pantalla

    private enum Estado { Explorando, EnBase, Terminada }

    private Estado _estado = Estado.Explorando;
    private bool _haSalido;
    private bool _esperandoParada;

    private GasolinaCoche _gasolina;
    private InventarioCoche _inventario;
    private EntradaCoche _entrada;

    private Vector3 _posicionInicio;
    private Quaternion _rotacionInicio;

    public bool Explorando => _estado == Estado.Explorando;
    public bool EnBase => _estado == Estado.EnBase;
    public bool Terminada => _estado == Estado.Terminada;
    public bool ViajeEnCurso => _haSalido && _estado == Estado.Explorando;   // lo lee el aro de la base

    public event Action NuevaSalida;                   // te alejas de la base: se reponen pasajeros, coches, saltos...
    public event Action Llegada;                       // vuelves a la base tras un viaje: se cobran pasajeros y remolques
    public event Action<ResumenSalida> SalidaTerminada;   // sin gasolina
    public event Action Rescatado;                     // la grúa te ha dejado en la base

    private void Awake()
    {
        if (_coche == null)
        {
            MotorCoche motor = FindFirstObjectByType<MotorCoche>();
            if (motor != null) _coche = motor.GetComponent<Rigidbody>();
        }
        if (_camara == null) _camara = FindFirstObjectByType<CamaraSprung>();

        if (_coche == null)
        {
            Debug.LogError("SalidaManager: no encuentro el coche. Arrastra Patrol al campo Coche.", this);
            enabled = false;
            return;
        }

        _gasolina = _coche.GetComponent<GasolinaCoche>();
        _inventario = _coche.GetComponent<InventarioCoche>();
        _entrada = _coche.GetComponent<EntradaCoche>();

        if (_gasolina == null) Debug.LogError("SalidaManager: Patrol no tiene GasolinaCoche.", this);
        if (_inventario == null) Debug.LogError("SalidaManager: Patrol no tiene InventarioCoche.", this);
        if (_entrada == null) Debug.LogError("SalidaManager: Patrol no tiene EntradaCoche.", this);
        if (_camara == null) Debug.LogWarning("SalidaManager: no hay CamaraSprung; la cámara no se recolocará.", this);

        // El punto de inicio (y de rescate) es donde has colocado el coche en la escena, en la base
        _posicionInicio = _coche.position;
        _rotacionInicio = _coche.rotation;
    }

    private void OnEnable()
    {
        if (_gasolina != null) _gasolina.SeAgoto += AlAgotarse;
    }

    private void OnDisable()
    {
        if (_gasolina != null) _gasolina.SeAgoto -= AlAgotarse;
    }

    private void Update()
    {
        // El viaje empieza al alejarte lo suficiente de la base
        if (_estado != Estado.Explorando || _haSalido) return;

        float distancia2 = (_coche.position - _posicionInicio).sqrMagnitude;
        if (distancia2 <= _distanciaParaContarSalida * _distanciaParaContarSalida) return;

        _haSalido = true;
        NuevaSalida?.Invoke();
    }

    // ---------- Base ----------

    // La llama ZonaBase cada fotograma: si el coche está dentro de su aro o no
    public void EnZona(bool dentro)
    {
        if (_estado == Estado.Terminada) return;

        if (dentro && _estado == Estado.Explorando)
        {
            _estado = Estado.EnBase;
            if (_haSalido) Llegar();
        }
        else if (!dentro && _estado == Estado.EnBase)
        {
            _estado = Estado.Explorando;
        }
    }

    private void Llegar()
    {
        _haSalido = false;
        Llegada?.Invoke();
    }

    // ---------- Sin gasolina ----------

    private void AlAgotarse()
    {
        if (_estado == Estado.Terminada || _esperandoParada) return;
        _esperandoParada = true;
        StartCoroutine(SinGasolinaTrasParar());
    }

    private IEnumerator SinGasolinaTrasParar()
    {
        // Esperamos a que el coche casi se pare, pero con un tope por si se queda deslizando
        float tiempo = 0f;
        while (_coche.linearVelocity.magnitude > _velocidadParada && tiempo < _esperaMaxima)
        {
            tiempo += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(_pausaTrasParar);

        _esperandoParada = false;
        if (_estado == Estado.EnBase || _gasolina.TieneGasolina) yield break;   // has llegado a la base rodando

        TerminarSinGasolina();
    }

    private void TerminarSinGasolina()
    {
        _estado = Estado.Terminada;
        _entrada.Bloqueada = true;

        int perdidas = _inventario.PerderFraccion(_fraccionPerdida);
        SalidaTerminada?.Invoke(new ResumenSalida
        {
            Motivo = MotivoFin.SinGasolina,
            PiezasPerdidas = perdidas,
            FraccionPerdida = _fraccionPerdida,
            EnMaletero = _inventario.Instantanea()
        });

        StartCoroutine(GruaTrasPausa());
    }

    // Con el resumen en pantalla (en negro), la grúa te deja en la base
    private IEnumerator GruaTrasPausa()
    {
        yield return new WaitForSeconds(_duracionPantalla);

        _coche.linearVelocity = Vector3.zero;
        _coche.angularVelocity = Vector3.zero;
        _coche.position = _posicionInicio;
        _coche.rotation = _rotacionInicio;
        Physics.SyncTransforms();
        if (_camara != null) _camara.Recolocar();

        _gasolina.AsegurarMinimo(_gasolinaMinima);

        _haSalido = false;
        _entrada.Bloqueada = false;
        _estado = Estado.EnBase;   // ya en el aro: salen los botones de la tienda
        Rescatado?.Invoke();
    }

    // Para probar sin tener que ir hasta la base o vaciar el depósito:
    // clic derecho en el título del componente, con el juego en marcha
    [ContextMenu("TEST: terminar sin gasolina")]
    private void ProbarSinGasolina()
    {
        if (Application.isPlaying && _estado != Estado.Terminada) TerminarSinGasolina();
    }

    [ContextMenu("TEST: llegar a la base")]
    private void ProbarLlegada()
    {
        if (Application.isPlaying && _estado != Estado.Terminada) Llegar();
    }
}
