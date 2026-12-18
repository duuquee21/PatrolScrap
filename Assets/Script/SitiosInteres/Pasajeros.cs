using System.Collections.Generic;
using UnityEngine;

// Personas que piden que las lleves a la tienda. Te paras a su lado y suben; pagan al llegar a la base (Llegada).
// Una cada vez. Si te quedas sin gasolina, se van sin pagar
public class Pasajeros : MonoBehaviour
{
    [Header("Recoger")]
    [SerializeField] private float _radio = 7f;              // m del aro
    [SerializeField] private float _segundosParado = 1.5f;

    [Header("Pago")]
    [SerializeField] private int _pagoFijo = 20;
    [SerializeField] private float _pagoPorMetro = 0.12f;    // según la distancia en línea recta a la base
    [SerializeField] private float _golpeFuerte = 8f;        // m/s: un choque así asusta al pasajero
    [SerializeField, Range(0f, 0.5f)] private float _descuentoPorGolpe = 0.1f;
    [SerializeField, Range(0f, 1f)] private float _pagoMinimo = 0.5f;   // por muchos golpes que des, paga al menos esta parte

    private class Parada
    {
        public Transform Lugar;
        public PersonaAnimada Persona;
        public AroParada Aro;
        public MarcaMapa Marca;
        public bool Esperando;
    }

    private const string Clave = "pasajero";

    private readonly List<Parada> _paradas = new List<Parada>();
    private SalidaManager _salida;
    private bool _ocupado;
    private int _pago;         // lo acordado al subir
    private float _parte = 1f; // lo que queda tras los golpes

    private void Start()
    {
        _salida = SitiosInteres.Salida;
        if (_salida != null)
        {
            _salida.Llegada += Pagar;
            _salida.SalidaTerminada += AlTerminar;
            _salida.NuevaSalida += Reponer;
        }
        if (SitiosInteres.Coche != null) SitiosInteres.Coche.gameObject.AddComponent<AvisoGolpes>().Golpe += AlGolpear;
    }

    private void OnDestroy()
    {
        if (_salida == null) return;
        _salida.Llegada -= Pagar;
        _salida.SalidaTerminada -= AlTerminar;
        _salida.NuevaSalida -= Reponer;
    }

    // La llama SitiosInteres con cada sitio de este tipo
    public void AnadirSitio(Transform lugar)
    {
        Parada parada = new Parada { Lugar = lugar };
        parada.Persona = PersonaAnimada.Crear(SitiosInteres.Instancia.PrefabPersona, lugar.position, Random.value * 360f, lugar);
        parada.Aro = lugar.gameObject.AddComponent<AroParada>();
        parada.Aro.Configurar(_radio, _segundosParado, () => parada.Esperando && !_ocupado);
        parada.Aro.Completado += () => Subir(parada);
        parada.Marca = MarcasMapa.Nueva(IconoMapa.Persona, null, lugar.position, SitiosInteres.Instancia.AlcanceBrujula, UiMinima.Verde);
        _paradas.Add(parada);
        Poner(parada, true);
    }

    private static void Poner(Parada parada, bool esperando)
    {
        parada.Esperando = esperando;
        parada.Persona.gameObject.SetActive(esperando);
        parada.Aro.Mostrar(esperando);
        parada.Marca.Visible = esperando;
    }

    private void Subir(Parada parada)
    {
        if (_ocupado || (_salida != null && !_salida.Explorando)) return;

        Vector3 camino = parada.Lugar.position - SitiosInteres.Instancia.Base;
        camino.y = 0f;
        _pago = _pagoFijo + Mathf.RoundToInt(camino.magnitude * _pagoPorMetro);
        _parte = 1f;
        _ocupado = true;
        Poner(parada, false);

        SitiosInteres.Avisar(UiMinima.Claro, IconoMapa.Persona, IconoMapa.Base);
        ActualizarHud();
    }

    private void AlGolpear(float impacto)
    {
        if (!_ocupado || impacto < _golpeFuerte) return;
        _parte = Mathf.Max(_pagoMinimo, _parte - _descuentoPorGolpe);
        ActualizarHud();
    }

    private int PagoActual => Mathf.RoundToInt(_pago * _parte);

    private void ActualizarHud()
    {
        HudConduccion hud = SitiosInteres.Instancia != null ? SitiosInteres.Instancia.Hud : null;
        if (hud != null) hud.PonerEncargo(Clave, _ocupado ? new object[] { IconoMapa.Persona, PagoActual + UiMinima.Moneda } : null);
    }

    // Has llegado a la base con alguien: paga y se baja
    private void Pagar()
    {
        if (!_ocupado) return;
        if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(PagoActual);
        SitiosInteres.Avisar(UiMinima.Verde, IconoMapa.Persona, "+" + PagoActual + UiMinima.Moneda);
        _ocupado = false;
        ActualizarHud();
    }

    // Sin gasolina: se va sin pagar
    private void AlTerminar(ResumenSalida resumen)
    {
        _ocupado = false;
        ActualizarHud();
    }

    private void Reponer()
    {
        foreach (Parada parada in _paradas)
        {
            if (!parada.Esperando) Poner(parada, true);
        }
    }
}

// Cuenta a otros sistemas lo fuerte que choca el coche. Romper cajas y coches no cuenta: es a lo que se juega
public class AvisoGolpes : MonoBehaviour
{
    public event System.Action<float> Golpe;

    private void OnCollisionEnter(Collision colision)
    {
        if (colision.collider.GetComponentInParent<Destruible>() != null) return;
        Golpe?.Invoke(colision.relativeVelocity.magnitude);
    }
}
