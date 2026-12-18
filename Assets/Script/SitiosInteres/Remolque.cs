using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Remolcar coches averiados. Te paras a su lado, se engancha con una cuerda y te sigue hasta la tienda.
// No usa articulaciones de física: el coche de atrás se coloca por código, así nunca sale volando
public class Remolque : MonoBehaviour
{
    [Header("Enganchar")]
    [SerializeField] private float _radio = 7.5f;               // m del aro
    [SerializeField] private float _segundosParado = 1.5f;

    [Header("Cuerda")]
    [SerializeField] private float _largoCuerda = 2.6f;         // m
    [SerializeField] private float _distanciaMinima = 1.1f;     // m: si das marcha atrás, lo empujas a partir de aquí
    [SerializeField] private Vector3 _enganche = new Vector3(0f, -0.1f, -1.35f);   // en el coche del jugador
    [SerializeField] private Color _colorCuerda = new Color(0.45f, 0.34f, 0.22f);

    [Header("Peso")]
    [SerializeField, Range(0.3f, 1f)] private float _velocidadRemolcando = 0.8f;   // parte de la velocidad normal

    private class Sitio
    {
        public Transform Lugar;
        public float Giro;
        public CocheAveriado Coche;      // null si ya se ha llevado a la tienda
        public AroParada Aro;
        public MarcaMapa Marca;
    }

    private const string Clave = "remolque";
    private const int PuntosCuerda = 9;

    private readonly List<Sitio> _sitios = new List<Sitio>();
    private EncargosTaller _taller;
    private SalidaManager _salida;
    private MotorCoche _motor;
    private LineRenderer _cuerda;

    private Sitio _actual;               // lo que se está remolcando
    private Vector3 _delante, _detras;   // enganche y eje trasero del coche remolcado
    private float _caidaDelante, _caidaDetras;

    private void Start()
    {
        _taller = GetComponent<EncargosTaller>();
        _salida = SitiosInteres.Salida;
        if (_salida != null)
        {
            _salida.Llegada += AlLlegar;
            _salida.SalidaTerminada += AlTerminar;
            _salida.NuevaSalida += Reponer;
        }
        if (SitiosInteres.Coche != null) _motor = SitiosInteres.Coche.GetComponent<MotorCoche>();

        GameObject objeto = new GameObject("Cuerda");
        objeto.transform.SetParent(transform, false);
        _cuerda = objeto.AddComponent<LineRenderer>();
        _cuerda.sharedMaterial = Efectos.Material;
        _cuerda.widthMultiplier = 0.12f;
        _cuerda.startColor = _cuerda.endColor = _colorCuerda;
        _cuerda.positionCount = PuntosCuerda;
        _cuerda.enabled = false;
    }

    private void OnDestroy()
    {
        if (_salida == null) return;
        _salida.Llegada -= AlLlegar;
        _salida.SalidaTerminada -= AlTerminar;
        _salida.NuevaSalida -= Reponer;
    }

    // ---------- Sitios ----------

    // La llama SitiosInteres con cada sitio de este tipo
    public void AnadirSitio(Transform lugar)
    {
        Sitio sitio = new Sitio { Lugar = lugar, Giro = Random.value * 360f };
        sitio.Marca = MarcasMapa.Nueva(IconoMapa.Coche, null, lugar.position, SitiosInteres.Instancia.AlcanceBrujula, UiMinima.Verde);

        // El aro va en su propio objeto y fuera del sitio: si sueltas el coche en otro lado se va con él,
        // y no se apaga al alejarte de donde estaba al principio
        GameObject objeto = new GameObject("AroAveriado");
        objeto.transform.SetParent(transform, false);
        objeto.transform.position = lugar.position;
        sitio.Aro = objeto.AddComponent<AroParada>();
        sitio.Aro.Configurar(_radio, _segundosParado, () => _actual == null && sitio.Coche != null);
        sitio.Aro.Completado += () => Enganchar(sitio);

        _sitios.Add(sitio);
        PonerCoche(sitio);
    }

    // Un coche nuevo, en el sitio de siempre
    private void PonerCoche(Sitio sitio)
    {
        sitio.Coche = CocheAveriado.Crear(sitio.Lugar.position, sitio.Giro, sitio.Lugar);
        sitio.Coche.Aparcar(sitio.Lugar.position, Quaternion.Euler(0f, sitio.Giro, 0f));
        ActivarSitio(sitio, sitio.Lugar.position);
    }

    private void ActivarSitio(Sitio sitio, Vector3 posicion)
    {
        sitio.Marca.Posicion = posicion;
        sitio.Marca.Visible = true;
        sitio.Aro.transform.position = posicion;
        sitio.Aro.Recolocar();
        sitio.Aro.Mostrar(true);
    }

    // ---------- Enganchar y soltar ----------

    private void Enganchar(Sitio sitio)
    {
        if (_actual != null || sitio.Coche == null || (_salida != null && !_salida.Explorando)) return;

        _actual = sitio;
        sitio.Aro.Mostrar(false);
        sitio.Marca.Visible = false;

        // Fuera del sitio: si no, se apagaría al alejarse de él
        sitio.Coche.transform.SetParent(transform, true);
        if (sitio.Coche.Dueno != null) sitio.Coche.Dueno.transform.SetParent(transform, true);
        sitio.Coche.PonerEnMarcha(true);

        Transform coche = sitio.Coche.transform;
        _delante = coche.position + coche.forward * CocheAveriado.Morro;
        _detras = _delante - coche.forward * CocheAveriado.EntreEnganche;
        _caidaDelante = _caidaDetras = 0f;

        _cuerda.enabled = true;
        if (_motor != null) _motor.FactorVelocidad = _velocidadRemolcando;
        HudConduccion hud = SitiosInteres.Instancia.Hud;
        if (hud != null) hud.PonerEncargo(Clave, IconoMapa.Coche, Accion.Soltar);   // [coche] [E]: con E (o Y) se suelta
        SitiosInteres.Avisar(UiMinima.Claro, IconoMapa.Coche, IconoMapa.Base);
    }

    // Deja de tirar. No decide qué pasa con el coche
    private CocheAveriado Desenganchar()
    {
        CocheAveriado coche = _actual.Coche;
        _actual = null;
        _cuerda.enabled = false;
        if (_motor != null) _motor.FactorVelocidad = 1f;
        HudConduccion hud = SitiosInteres.Instancia != null ? SitiosInteres.Instancia.Hud : null;
        if (hud != null) hud.PonerEncargo(Clave);
        return coche;
    }

    // Se queda donde está, y se puede volver a enganchar
    private void Soltar()
    {
        Sitio sitio = _actual;
        CocheAveriado coche = Desenganchar();
        coche.Aparcar(coche.transform.position, Quaternion.Euler(0f, coche.transform.eulerAngles.y, 0f));
        ActivarSitio(sitio, coche.transform.position);
    }

    private void Update()
    {
        if (_actual == null || (_salida != null && !_salida.Explorando)) return;

        if (Controles.Pulsado(Accion.Soltar)) Soltar();
    }

    // ---------- Seguir al coche ----------

    // En LateUpdate, cuando el coche ya tiene su posición suavizada de este fotograma
    private void LateUpdate()
    {
        if (_actual == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 gancho = SitiosInteres.Coche.transform.TransformPoint(_enganche);

        // El morro va a donde tira la cuerda, sin que se estire ni se monte encima
        Vector3 cuerda = EnPlano(_delante - gancho);
        if (cuerda.sqrMagnitude < 0.0001f) cuerda = -SitiosInteres.Coche.transform.forward;
        float largo = Mathf.Clamp(cuerda.magnitude, _distanciaMinima, _largoCuerda);
        Vector3 nuevo = EnPlano(gancho) + cuerda.normalized * largo;
        float avance = (nuevo - EnPlano(_delante)).magnitude;

        // El eje trasero lo sigue a una distancia fija: así toma las curvas como un coche de verdad
        Vector3 eje = EnPlano(nuevo - _detras).normalized;
        Vector3 atras = nuevo - eje * CocheAveriado.EntreEnganche;
        float sentido = Vector3.Dot(nuevo - EnPlano(_delante), eje) < 0f ? -1f : 1f;

        _delante = Apoyar(nuevo, _delante.y, ref _caidaDelante, dt, out Vector3 normal);
        _detras = Apoyar(atras, _detras.y, ref _caidaDetras, dt, out Vector3 normalDetras);

        Vector3 hacia = (_delante - _detras).normalized;
        Vector3 arriba = normal + normalDetras + Vector3.up;
        Transform coche = _actual.Coche.transform;
        coche.SetPositionAndRotation(_delante - hacia * CocheAveriado.Morro, Quaternion.LookRotation(hacia, arriba));

        _actual.Coche.GirarRuedas(avance * sentido);
        _actual.Coche.Recorrido += avance;
        DibujarCuerda(gancho, _delante + Vector3.up * 0.36f, largo);
    }

    private static Vector3 EnPlano(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // Pegado al suelo, pero si el suelo baja de golpe (un salto) cae con su peso
    private static Vector3 Apoyar(Vector3 punto, float alturaAnterior, ref float caida, float dt, out Vector3 normal)
    {
        normal = Vector3.up;
        if (!SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) return new Vector3(punto.x, alturaAnterior, punto.z);

        normal = golpe.normal;
        float suelo = golpe.point.y;
        caida -= 9.81f * dt;
        float altura = alturaAnterior + caida * dt;
        if (altura <= suelo)
        {
            // Conserva la velocidad con la que sube la rampa, para salir volando al acabar
            caida = Mathf.Clamp((suelo - alturaAnterior) / dt, 0f, 8f);
            altura = suelo;
        }
        return new Vector3(punto.x, altura, punto.z);
    }

    // Floja si está cerca, recta cuando tira
    private void DibujarCuerda(Vector3 desde, Vector3 hasta, float largo)
    {
        float comba = Mathf.Sqrt(Mathf.Max(0f, _largoCuerda * _largoCuerda - largo * largo)) * 0.35f + 0.05f;
        for (int i = 0; i < PuntosCuerda; i++)
        {
            float t = i / (float)(PuntosCuerda - 1);
            _cuerda.SetPosition(i, Vector3.Lerp(desde, hasta, t) + Vector3.down * (comba * 4f * t * (1f - t)));
        }
    }

    // ---------- Llegada a la tienda y fin de la salida ----------

    // Has llegado a la base remolcando: en cuanto te paras, se suelta y aparca en el taller
    private void AlLlegar()
    {
        if (_actual != null) StartCoroutine(EntregarAlParar(_actual));
    }

    private IEnumerator EntregarAlParar(Sitio sitio)
    {
        Rigidbody coche = SitiosInteres.Coche;
        float parado = 0f;
        while (parado < 0.4f)
        {
            if (_actual != sitio || _salida == null || !_salida.EnBase) yield break;   // te has vuelto a ir
            parado = coche.linearVelocity.magnitude < 1.5f ? parado + Time.deltaTime : 0f;
            yield return null;
        }

        Vector3 antes = sitio.Coche.transform.position;
        CocheAveriado averiado = Desenganchar();
        if (_taller.Recibir(averiado))
        {
            // Sin pantalla en negro que lo tape: una nube de polvo donde estaba y donde aparca
            Polvo(antes);
            Polvo(averiado.transform.position);
            sitio.Coche = null;
        }
        else
        {
            Devolver(sitio, averiado);   // el taller está lleno
        }
    }

    // Sin gasolina: el coche vuelve a su sitio (con la pantalla ya en negro)
    private void AlTerminar(ResumenSalida resumen)
    {
        if (_actual == null) return;
        StartCoroutine(DevolverEnNegro(_actual));
    }

    private IEnumerator DevolverEnNegro(Sitio sitio)
    {
        yield return new WaitForSeconds(1f);
        if (_actual != sitio) yield break;
        Devolver(sitio, Desenganchar());
    }

    private void Devolver(Sitio sitio, CocheAveriado coche)
    {
        coche.transform.SetParent(sitio.Lugar, true);
        if (coche.Dueno != null) coche.Dueno.transform.SetParent(sitio.Lugar, true);
        coche.Recorrido = 0f;
        coche.Aparcar(sitio.Lugar.position, Quaternion.Euler(0f, sitio.Giro, 0f));
        ActivarSitio(sitio, sitio.Lugar.position);
    }

    private static void Polvo(Vector3 punto)
    {
        ParticleSystem polvo = Efectos.Humo(null, punto, new Color(0.85f, 0.75f, 0.58f, 0.8f), 70f, 1.1f, 1.2f, 2.2f, 1.6f);
        polvo.transform.position = punto;
        ParticleSystem.EmissionModule emision = polvo.emission;
        emision.rateOverTime = 0f;   // una sola bocanada
        polvo.Emit(40);
        Destroy(polvo.gameObject, 2.5f);
    }

    private void Reponer()
    {
        foreach (Sitio sitio in _sitios)
        {
            if (sitio.Coche == null) PonerCoche(sitio);
        }
    }
}
