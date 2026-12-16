using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Mapas del tesoro: a veces salen al romper algo. El mapa es una foto del sitio donde está enterrado el cofre,
// siempre junto a un hito. Solo se lleva uno a la vez y se conserva de una salida a otra
public class MapaTesoro : MonoBehaviour
{
    [Header("Probabilidad de que salga un mapa al romper")]
    [SerializeField, Range(0f, 1f)] private float _enCoches = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _enCajas = 0.12f;
    [SerializeField, Range(0f, 1f)] private float _enCactus = 0.02f;
    [SerializeField, Min(1)] private int _aseguradoTras = 8;      // coches o cajas rotos sin suerte: el siguiente trae mapa

    [Header("Tesoro")]
    [SerializeField] private float _distanciaMinima = 250f;       // m del coche al hito elegido
    [SerializeField] private Vector2Int _cantidadOro = new Vector2Int(2, 4);
    [SerializeField] private Vector2Int _cantidadPiezas = new Vector2Int(4, 7);
    [SerializeField] private int _dinero = 60;

    private const float DistanciaAlHito = 15.5f;   // m: dentro de la zona llana del hito
    private const float RadioRecoger = 3.2f;       // m para coger el mapa
    private const float DistanciaPerdido = 150f;   // m: si te alejas tanto sin cogerlo, se pierde y puede salir otro
    private const float RadioCofre = 4f;           // m para que salga el cofre
    private const int AnchoFoto = 360;
    private const int AltoFoto = 250;

    private Transform _mapaSuelto;       // el mapa enrollado que espera en el suelo
    private Vector3 _puntoMapa;
    private float _cogibleDesde;
    private int _sinSuerte;

    private bool _buscando;
    private Vector3 _destino;
    private GameObject _cofre;
    private Texture2D _foto;
    private Sitio _ultimo;

    private void OnEnable()
    {
        Destruible.AlRomperse += AlRomper;
        CactusRompible.AlRomperse += AlRomperCactus;
    }

    private void OnDisable()
    {
        Destruible.AlRomperse -= AlRomper;
        CactusRompible.AlRomperse -= AlRomperCactus;
    }

    private void OnDestroy()
    {
        if (_foto != null) Destroy(_foto);
    }

    // ---------- Encontrar el mapa ----------

    private void AlRomper(Destruible objeto)
    {
        if (_buscando || _mapaSuelto != null) return;   // mientras hay un mapa en juego la suerte no cuenta
        bool coche = objeto.name.StartsWith("Coche_");
        bool asegurado = ++_sinSuerte >= _aseguradoTras;
        ProbarSuerte(objeto.transform.position, asegurado ? 1f : coche ? _enCoches : _enCajas);
    }

    private void AlRomperCactus(Vector3 punto)
    {
        ProbarSuerte(punto, _enCactus);
    }

    private void ProbarSuerte(Vector3 punto, float probabilidad)
    {
        if (_buscando || _mapaSuelto != null || Random.value > probabilidad) return;
        if (!SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) return;

        _sinSuerte = 0;
        _puntoMapa = golpe.point + Vector3.up * 1.1f;
        _cogibleDesde = Time.time + 0.8f;
        _mapaSuelto = ModelosProvisionales.MapaEnrollado().transform;
        _mapaSuelto.SetParent(transform, false);
        _mapaSuelto.position = _puntoMapa;
    }

    private void Update()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null) return;

        if (_mapaSuelto != null)
        {
            float alto = Mathf.Max(0f, _cogibleDesde - Time.time) * 2.5f;   // cae desde arriba al aparecer
            _mapaSuelto.position = _puntoMapa + Vector3.up * (alto + Mathf.Sin(Time.time * 3f) * 0.2f);
            _mapaSuelto.rotation = Quaternion.Euler(0f, Time.time * 90f, 20f);

            float distancia = EnPlano(coche.position, _puntoMapa);
            bool cogido = Time.time >= _cogibleDesde && distancia < RadioRecoger;
            if (cogido || distancia > DistanciaPerdido)
            {
                Destroy(_mapaSuelto.gameObject);
                _mapaSuelto = null;
                if (cogido) Conseguir();
            }
        }

        if (_buscando && EnPlano(coche.position, _destino) < RadioCofre)
        {
            _buscando = false;
            StartCoroutine(Desenterrar());
        }
    }

    private static float EnPlano(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }

    // ---------- Buscar el tesoro ----------

    // También la usa la prueba del menú de SitiosInteres
    public void Conseguir()
    {
        if (_buscando) return;
        Sitio hito = ElegirHito();
        if (hito == null) return;

        _ultimo = hito;
        Vector3 centro = new Vector3(hito.Centro.x, hito.AlturaBase, hito.Centro.y);
        Vector3 lado = ElegirLado(centro);
        _destino = centro + lado * DistanciaAlHito;
        if (SitiosInteres.Suelo(_destino.x, _destino.z, out RaycastHit golpe)) _destino = golpe.point;

        // El cofre espera bajo la X
        _cofre = ModeloPiezas.Crear(SitiosInteres.Instancia.PrefabCofre, ModelosProvisionales.Cofre,
                                    _destino, Quaternion.LookRotation(lado), transform);
        new ModeloPiezas(_cofre.transform).Mostrar("MarcaX", true);
        PonerCofre(false);

        if (_foto != null) Destroy(_foto);
        _foto = Fotografiar(centro, lado);
        _buscando = true;

        string pie = SitiosInteres.Instancia.RumboDesdeBase(centro) + " de la base";
        HudConduccion hud = SitiosInteres.Instancia.Hud;
        if (hud != null) hud.MostrarFoto(_foto, pie);
        SitiosInteres.Avisar("un mapa del tesoro: busca " + SitiosInteres.Instancia.Hitos[hito.Variante].Descripcion, UiMinima.Ambar);
    }

    public bool Destino(out Vector3 punto)
    {
        punto = _destino;
        return _buscando;
    }

    // Un hito lejos del coche y distinto del último. Si no hay ninguno lejos, vale cualquiera
    private Sitio ElegirHito()
    {
        List<Sitio> lejos = new List<Sitio>();
        List<Sitio> todos = new List<Sitio>();
        Vector2 coche = new Vector2(SitiosInteres.Coche.position.x, SitiosInteres.Coche.position.z);

        foreach (Sitio sitio in SitiosInteres.Instancia.Sitios)
        {
            if (sitio.Tipo != TipoSitio.Hito || sitio == _ultimo) continue;
            todos.Add(sitio);
            if ((sitio.Centro - coche).magnitude > _distanciaMinima) lejos.Add(sitio);
        }

        List<Sitio> lista = lejos.Count > 0 ? lejos : todos;
        return lista.Count > 0 ? lista[Random.Range(0, lista.Count)] : null;
    }

    // Hacia qué lado del hito se entierra: uno donde no haya nada encima
    private static Vector3 ElegirLado(Vector3 centro)
    {
        Vector3 lado = Vector3.forward;
        for (int i = 0; i < 16; i++)
        {
            float angulo = Random.value * Mathf.PI * 2f;
            lado = new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo));
            if (!Physics.CheckSphere(centro + lado * DistanciaAlHito + Vector3.up * 2.6f, 2.2f, ~LayerMask.GetMask("Suelo"), QueryTriggerInteraction.Ignore)) break;
        }
        return lado;
    }

    // ---------- Foto ----------

    // Una cámara de un solo disparo, detrás de la X y mirando al hito, y la imagen pasada a sepia
    private Texture2D Fotografiar(Vector3 hito, Vector3 lado)
    {
        GameObject objeto = new GameObject("CamaraFoto");
        Camera camara = objeto.AddComponent<Camera>();
        if (Camera.main != null) camara.CopyFrom(Camera.main);
        camara.enabled = false;   // solo dibuja cuando se lo pedimos
        camara.fieldOfView = 44f;

        Vector3 perfil = Vector3.Cross(Vector3.up, lado);
        Vector3 posicion = _destino + lado * 15f + perfil * 5f + Vector3.up * 8f;
        if (SitiosInteres.Suelo(posicion.x, posicion.z, out RaycastHit golpe)) posicion.y = Mathf.Max(posicion.y, golpe.point.y + 4f);
        Vector3 mirada = Vector3.Lerp(_destino, hito, 0.6f) + Vector3.up * 2.2f;
        objeto.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(mirada - posicion));

        RenderTexture destino = RenderTexture.GetTemporary(AnchoFoto, AltoFoto, 24);
        camara.targetTexture = destino;
        camara.aspect = AnchoFoto / (float)AltoFoto;
        camara.Render();

        RenderTexture anterior = RenderTexture.active;
        RenderTexture.active = destino;
        Texture2D foto = new Texture2D(AnchoFoto, AltoFoto, TextureFormat.RGB24, false);
        foto.ReadPixels(new Rect(0, 0, AnchoFoto, AltoFoto), 0, 0);
        RenderTexture.active = anterior;

        camara.targetTexture = null;
        RenderTexture.ReleaseTemporary(destino);
        Destroy(objeto);

        Envejecer(foto);
        return foto;
    }

    private static void Envejecer(Texture2D foto)
    {
        Color[] pixeles = foto.GetPixels();
        Color oscuro = new Color(0.20f, 0.12f, 0.06f);
        Color claro = new Color(0.98f, 0.90f, 0.72f);

        for (int i = 0; i < pixeles.Length; i++)
        {
            float x = (i % foto.width) / (float)foto.width * 2f - 1f;
            float y = (i / foto.width) / (float)foto.height * 2f - 1f;
            float luz = Mathf.SmoothStep(0f, 1f, pixeles[i].grayscale * 1.05f);          // más contraste
            luz *= 1f - 0.4f * Mathf.Clamp01((x * x + y * y - 0.5f) / 1.5f);             // esquinas oscuras
            pixeles[i] = Color.Lerp(oscuro, claro, luz);
        }

        foto.SetPixels(pixeles);
        foto.Apply();
    }

    // ---------- Cofre ----------

    private void PonerCofre(bool visible)
    {
        ModeloPiezas piezas = new ModeloPiezas(_cofre.transform);
        foreach (string pieza in new[] { "Base", "Tapa", "Oro" }) piezas.Mostrar(pieza, visible);
    }

    private IEnumerator Desenterrar()
    {
        GameObject cofre = _cofre;
        _cofre = null;
        Vector3 punto = _destino;

        HudConduccion hud = SitiosInteres.Instancia.Hud;
        if (hud != null) hud.QuitarFoto();

        ModeloPiezas piezas = new ModeloPiezas(cofre.transform);
        piezas.Mostrar("MarcaX", false);
        foreach (string pieza in new[] { "Base", "Tapa", "Oro" }) piezas.Mostrar(pieza, true);

        ParticleSystem polvo = Efectos.Humo(transform, Vector3.zero, new Color(0.9f, 0.76f, 0.5f, 0.6f), 60f, 0.9f, 2.5f, 1.2f, 1.2f);
        polvo.transform.position = punto;

        // Se aparta del coche, para que no salga debajo
        Vector3 fuera = punto - SitiosInteres.Coche.position;
        fuera.y = 0f;
        fuera = fuera.sqrMagnitude > 0.01f ? fuera.normalized : SitiosInteres.Coche.transform.forward;
        Vector3 arriba = punto + fuera * 2.6f;
        if (SitiosInteres.Suelo(arriba.x, arriba.z, out RaycastHit golpe)) arriba = golpe.point;
        cofre.transform.rotation = Quaternion.LookRotation(-fuera);

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            float k = 1f - (1f - t) * (1f - t);
            cofre.transform.position = arriba + Vector3.down * (1.5f * (1f - k));
            yield return null;
        }
        cofre.transform.position = arriba;
        polvo.Stop();

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            piezas.Girar("Tapa", Vector3.right, -105f * t);
            yield return null;
        }

        if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(_dinero);
        SitiosInteres.Avisar("tesoro encontrado  +" + _dinero + UiMinima.Moneda, UiMinima.Ambar);
        if (SitiosInteres.Coche.TryGetComponent(out VibracionMando vibracion)) vibracion.Golpe(0.5f);

        foreach (MaterialChatarra pieza in Botin())
        {
            SitiosInteres.Instancia.SoltarPieza(pieza, arriba + Vector3.up * 1.2f, 4.5f);
            yield return new WaitForSeconds(0.08f);
        }

        yield return new WaitForSeconds(20f);
        Destroy(polvo.gameObject);
        Destroy(cofre);
    }

    private List<MaterialChatarra> Botin()
    {
        List<MaterialChatarra> botin = new List<MaterialChatarra>();
        IReadOnlyList<MaterialChatarra> piezas = SitiosInteres.Instancia.Piezas;

        int oro = Random.Range(_cantidadOro.x, _cantidadOro.y + 1);
        for (int i = 0; i < oro; i++) botin.Add(SitiosInteres.Instancia.Oro);

        // Las demás, de las más caras de dos al azar
        int otras = piezas.Count > 0 ? Random.Range(_cantidadPiezas.x, _cantidadPiezas.y + 1) : 0;
        for (int i = 0; i < otras; i++)
        {
            MaterialChatarra a = piezas[Random.Range(0, piezas.Count)];
            MaterialChatarra b = piezas[Random.Range(0, piezas.Count)];
            botin.Add(a.ValorBase >= b.ValorBase ? a : b);
        }
        return botin;
    }
}
