using System.Collections.Generic;
using UnityEngine;

// Mide los saltos del coche y los premia. Cada rampa paga una vez por salida
public class DetectorSalto : MonoBehaviour
{
    [Header("Qué cuenta como salto")]
    [SerializeField] private float _distanciaMinima = 12f;     // m en horizontal
    [SerializeField] private float _tiempoMinimo = 0.6f;       // s en el aire

    [Header("Premio (solo en las rampas del mapa)")]
    [SerializeField] private float _dineroPorMetro = 0.6f;
    [SerializeField] private float _multiplicadorCanon = 2f;

    private const float SaltoImposible = 120f;   // m: más que esto es un teletransporte

    private readonly HashSet<Sitio> _cobrados = new HashSet<Sitio>();
    private SuspensionCoche _suspension;
    private SalidaManager _salida;
    private bool _enAire;
    private float _tiempo;
    private Vector3 _despegue;

    private void Start()
    {
        if (SitiosInteres.Coche != null) _suspension = SitiosInteres.Coche.GetComponent<SuspensionCoche>();
        _salida = SitiosInteres.Salida;
        if (_salida != null) _salida.NuevaSalida += _cobrados.Clear;
    }

    private void OnDestroy()
    {
        if (_salida != null) _salida.NuevaSalida -= _cobrados.Clear;
    }

    private void FixedUpdate()
    {
        if (_suspension == null) return;

        int enSuelo = 0;
        foreach (DatosRueda rueda in _suspension.Ruedas)
        {
            if (rueda.EstaEnSuelo) enSuelo++;
        }

        Vector3 posicion = SitiosInteres.Coche.position;
        if (enSuelo == 0)
        {
            if (!_enAire)
            {
                _enAire = true;
                _tiempo = 0f;
                _despegue = posicion;
            }
            _tiempo += Time.fixedDeltaTime;
        }
        else if (_enAire && enSuelo >= 2)   // con una sola rueda aún puede volcar
        {
            _enAire = false;
            Aterrizar(posicion);
        }
    }

    private void Aterrizar(Vector3 posicion)
    {
        Vector3 recorrido = posicion - _despegue;
        recorrido.y = 0f;
        float distancia = recorrido.magnitude;
        if (_tiempo < _tiempoMinimo || distancia < _distanciaMinima || distancia > SaltoImposible) return;

        string texto = Mathf.RoundToInt(distancia) + " m";
        Sitio rampa = RampaDe(_despegue);

        if (rampa == null || _cobrados.Contains(rampa) || (rampa.Tipo == TipoSitio.Canon && !Cruza(rampa, posicion)))
        {
            SitiosInteres.Avisar(UiMinima.Claro, IconoMapa.Salto, texto);
            return;
        }

        _cobrados.Add(rampa);
        bool canon = rampa.Tipo == TipoSitio.Canon;
        int dinero = Mathf.RoundToInt(distancia * _dineroPorMetro * (canon ? _multiplicadorCanon : 1f));
        if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(dinero);
        SitiosInteres.Avisar(canon ? UiMinima.Ambar : UiMinima.Claro, IconoMapa.Salto, texto + "   +" + dinero + UiMinima.Moneda);
    }

    private static Sitio RampaDe(Vector3 punto)
    {
        if (SitiosInteres.Instancia == null) return null;
        foreach (Sitio sitio in SitiosInteres.Instancia.Sitios)
        {
            if (sitio.EsSalto && sitio.Ocupa(punto.x, punto.z, 0f)) return sitio;
        }
        return null;
    }

    // Despega a un lado del hueco y cae al otro
    private bool Cruza(Sitio canon, Vector3 posicion)
    {
        float antes = ALoLargo(canon, _despegue);
        float despues = ALoLargo(canon, posicion);
        return antes * despues < 0f && Mathf.Abs(despues) > SaltoTerreno.HuecoCanon * 0.5f - 1f;
    }

    private static float ALoLargo(Sitio sitio, Vector3 p)
    {
        return (p.x - sitio.Centro.x) * sitio.Direccion.x + (p.z - sitio.Centro.y) * sitio.Direccion.y;
    }
}
