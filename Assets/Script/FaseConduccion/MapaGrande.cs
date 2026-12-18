using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Mapa grande con M / View del mando (no hay minimapa: el HUD solo lleva la brújula).
//   - Un mapa de papel, con el norte arriba. Sin rocas, cactus ni animales de verdad: solo curvas de nivel, la tienda y
//     los sitios de interés dibujados a tinta (ver DibujosMapa), con su nombre. Se descubre conduciendo.
//   - Encima, solo lo imprescindible: tu coche, el rastro de la salida, la base y tu marca (que sale en la brújula).
//   - Las teclas y los botones salen de Controles; la ayuda de abajo son sus iconos.
// Se añade solo al objeto del HUD al cargar la escena; si lo pones tú a mano, se respetan tus ajustes.
public class MapaGrande : MonoBehaviour
{
    [Header("Mapa grande")]
    [SerializeField] private float _ladoMapaGrande = 880f;
    [SerializeField] private float _metrosAlAbrir = 300f;               // ancho visible al abrirlo, centrado en el coche
    [SerializeField] private float _metrosMinimos = 90f;                // zoom máximo
    [SerializeField] private bool _pausarConMapa = true;

    [Header("Papel del mapa grande")]
    [SerializeField] private float _metrosPorPixel = 0.5f;
    [SerializeField] private float _exagerarRelieve = 1.6f;
    [SerializeField] private float _curvasCada = 3f;                    // m entre curvas de nivel (0 = sin curvas); una de cada 5, más marcada
    [SerializeField] private float _pendienteRayado = 0.45f;            // a partir de esta pendiente, rayas de tinta cuesta abajo
    [SerializeField] private Color _papel = new Color(0.92f, 0.84f, 0.67f);
    [SerializeField] private Color _tintaCurvas = new Color(0.55f, 0.40f, 0.26f);
    [SerializeField] private Color _tintaRuta = new Color(0.66f, 0.18f, 0.13f, 0.85f);   // tu rastro en el mapa grande

    [Header("Rastro")]
    [SerializeField] private float _grosorRastro = 3f;
    [SerializeField] private float _pasoRastro = 2f;                    // m entre puntos

    [Header("Marca del jugador")]
    [SerializeField] private Color _colorMarca = new Color(0.95f, 0.62f, 0.18f);
    [SerializeField] private float _radioLlegada = 15f;                 // m: al llegar, la marca se quita sola

    [Header("Mapa que se descubre conduciendo")]
    [SerializeField] private bool _descubrir = true;
    [SerializeField] private float _radioDescubierto = 110f;            // m alrededor de por donde pasas
    [SerializeField] private float _distanciaVerHitos = 320f;           // m: los hitos se ven de lejos y se dibujan antes
    [SerializeField] private int _resolucionNiebla = 256;
    [SerializeField] private Color _colorNiebla = new Color(0.89f, 0.81f, 0.64f);   // papel en blanco: aún no lo has recorrido

    private static readonly Color Claro = new Color(0.98f, 0.96f, 0.92f);
    private static readonly Color Sombra = new Color(0f, 0f, 0f, 0.35f);

    private HudConduccion _hud;
    private Transform _coche;
    private SalidaManager _salida;
    private Vector3 _base;
    private Vector3 _centroMapa;
    private float _ladoMundo;            // m del cuadrado que cubre el mapa grande
    private bool _listo;
    private Texture2D _relieve;          // el papel, con las curvas de nivel

    // Marca del jugador
    private bool _hayMarca;
    private Vector3 _marca;
    private MarcaMapa _marcaBrujula;
    private Image _marcaGrande;
    private RectTransform _marcoGrande;
    private Vector2 _ratonAlPulsar;

    // Lo descubierto
    private Texture2D _nieblaTex;
    private Color32[] _nieblaPix;
    private bool _nieblaSucia;
    private Vector3 _ultimoDescubierto = new Vector3(float.MaxValue, 0f, 0f);
    private readonly HashSet<Sitio> _hitosVistos = new HashSet<Sitio>();

    // Rastro (en el mundo)
    private readonly List<Vector3> _rastro = new List<Vector3>();
    private readonly List<Vector2> _rastroVistaGrande = new List<Vector2>();
    private Vector3 _ultimoPunto;
    private bool _hayUltimo;

    // Mapa grande
    private GameObject _grande;
    private Canvas _lienzoGrande;
    private RectTransform _fondoGrande, _encimaGrande, _cocheGrande;
    private Image _baseGrande;
    private RectTransform _capaDibujos;
    private LineaUI _lineaGrande;
    private Vector2 _vistaCentro;      // m (X, Z) del centro de lo que se ve
    private float _vistaMetros;        // m de ancho de lo que se ve
    private bool _abierto;
    private float _escalaTiempo = 1f;

    // Dibujos a tinta del mapa grande: se hacen la primera vez que se abre
    private class Dibujo
    {
        public RectTransform Rect;
        public Vector3 Punto;
        public float Metros, Minimo, Maximo;   // tamaño: los metros que ocupa en el mapa, entre un mínimo y un máximo en px
        public Vector2 Desfase;                // en tamaños del propio dibujo
        public Func<bool> Visible;
    }

    private readonly List<Dibujo> _dibujos = new List<Dibujo>();
    private readonly List<Sprite> _spritesDibujo = new List<Sprite>();
    private bool _dibujado;
    private Font _letra;

    // ---------------------------------------------------------------- arranque

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        Poner();
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
    }

    private static void AlCargar(Scene escena, LoadSceneMode modo) => Poner();

    private static void Poner()
    {
        if (FindFirstObjectByType<MapaGrande>() != null) return;
        HudConduccion hud = FindFirstObjectByType<HudConduccion>();
        if (hud == null || FindFirstObjectByType<TerrenoArena>() == null) return;
        hud.gameObject.AddComponent<MapaGrande>();
    }

    private void Start()
    {
        _hud = GetComponent<HudConduccion>();
        if (_hud == null) _hud = FindFirstObjectByType<HudConduccion>();

        MotorCoche motor = FindFirstObjectByType<MotorCoche>();
        TerrenoArena terreno = FindFirstObjectByType<TerrenoArena>();
        Renderer render = terreno != null ? terreno.GetComponent<Renderer>() : null;
        if (motor == null || render == null)
        {
            enabled = false;
            return;
        }
        _coche = motor.transform;

        ZonaBase zona = FindFirstObjectByType<ZonaBase>();
        TiendaDestino tienda = FindFirstObjectByType<TiendaDestino>();
        _base = zona != null ? zona.transform.position : tienda != null ? tienda.transform.position : Vector3.zero;

        _salida = FindFirstObjectByType<SalidaManager>();
        if (_salida != null) _salida.NuevaSalida += BorrarRastro;

        Bounds limites = render.bounds;
        _centroMapa = limites.center;
        _ladoMundo = Mathf.Max(limites.size.x, limites.size.z);

        GenerarRelieve(terreno);
        CrearNiebla();
        ConstruirMapaGrande();
        _listo = true;
    }

    private void OnDestroy()
    {
        if (_salida != null) _salida.NuevaSalida -= BorrarRastro;
        if (_abierto) Time.timeScale = _escalaTiempo;
        if (_relieve != null) Destroy(_relieve);
        if (_nieblaTex != null) Destroy(_nieblaTex);
        if (_marcaBrujula != null) MarcasMapa.Quitar(_marcaBrujula);
        foreach (Sprite sprite in _spritesDibujo)
        {
            if (sprite != null) Destroy(sprite.texture);
        }
    }

    // ---------------------------------------------------------------- rastro

    private void BorrarRastro()
    {
        _rastro.Clear();
        _hayUltimo = false;
    }

    private void ApuntarRastro()
    {
        if (_salida != null && !_salida.Explorando) { _hayUltimo = false; return; }

        Vector3 p = _coche.position;
        if (_hayUltimo && (p - _ultimoPunto).sqrMagnitude < _pasoRastro * _pasoRastro) return;

        // Un salto de más de 25 m es una recolocación: corta la línea
        if (_hayUltimo && (p - _ultimoPunto).sqrMagnitude > 625f) _rastro.Add(new Vector3(float.NaN, 0f, 0f));
        _rastro.Add(p);
        _ultimoPunto = p;
        _hayUltimo = true;

        if (_rastro.Count > 12000)
        {
            for (int i = 6000; i > 0; i -= 2) _rastro.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- bucle

    private void Update()
    {
        if (!_listo) return;

        bool hudVisible = _hud != null && _hud.isActiveAndEnabled;
        bool enJuego = _salida == null || !_salida.Terminada;   // también en la base; no con el resumen de sin gasolina

        LeerTecla(hudVisible && enJuego);
        if (_abierto && (!hudVisible || !enJuego)) Cerrar();
        ApuntarRastro();
        Descubrir();
        ComprobarLlegada();
    }

    // Después de que el coche se haya movido
    private void LateUpdate()
    {
        if (_listo && _abierto) ActualizarMapaGrande();
    }

    private void LeerTecla(bool puedeAbrir)
    {
        bool pulsado = Controles.Pulsado(Accion.Mapa);
        bool atras = Controles.Pulsado(Accion.Cerrar);
        if (_abierto && (pulsado || atras)) Cerrar();
        else if (!_abierto && pulsado && puedeAbrir) Abrir();
    }

    private float Rumbo()
    {
        Vector3 f = _coche.forward;
        return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;   // 0 = norte (+Z), 90 = este
    }

    // ---------------------------------------------------------------- marca del jugador

    private void PonerMarca(Vector3 punto)
    {
        if (SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) punto = golpe.point;
        _marca = punto;
        _hayMarca = true;
        if (_marcaBrujula == null) _marcaBrujula = MarcasMapa.Nueva(IconoMapa.Hito, null, punto, 0f, _colorMarca);
        _marcaBrujula.Posicion = punto;
        _marcaBrujula.Visible = true;
    }

    private void QuitarMarca()
    {
        _hayMarca = false;
        if (_marcaBrujula != null) _marcaBrujula.Visible = false;
    }

    private void ComprobarLlegada()
    {
        if (!_hayMarca) return;
        Vector3 d = _marca - _coche.position;
        if (new Vector2(d.x, d.z).magnitude > _radioLlegada) return;
        QuitarMarca();
        SitiosInteres.Avisar(_colorMarca, IconoMapa.Hito, IconoMapa.Ok);
    }

    // ---------------------------------------------------------------- lo descubierto

    private void CrearNiebla()
    {
        int n = Mathf.Clamp(_resolucionNiebla, 64, 1024);
        _nieblaTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        _nieblaPix = new Color32[n * n];
        byte tapado = (byte)(_descubrir ? 255 : 0);
        for (int i = 0; i < _nieblaPix.Length; i++) _nieblaPix[i] = new Color32(255, 255, 255, tapado);
        if (_descubrir) Destapar(_base, _radioDescubierto * 1.4f);
        _nieblaSucia = true;
    }

    private void Descubrir()
    {
        if (!_descubrir || _nieblaPix == null) return;

        Vector3 p = _coche.position;
        if ((p - _ultimoDescubierto).sqrMagnitude > 25f)
        {
            Destapar(p, _radioDescubierto);
            _ultimoDescubierto = p;
        }

        // Los hitos se ven desde lejos: en cuanto entran a la vista, se dibujan en el mapa
        SitiosInteres sitios = SitiosInteres.Instancia;
        if (sitios == null) return;
        foreach (Sitio sitio in sitios.Sitios)
        {
            if (sitio.Tipo != TipoSitio.Hito || _hitosVistos.Contains(sitio)) continue;
            Vector2 d = sitio.Centro - new Vector2(p.x, p.z);
            if (d.sqrMagnitude > _distanciaVerHitos * _distanciaVerHitos) continue;
            _hitosVistos.Add(sitio);
            Destapar(new Vector3(sitio.Centro.x, 0f, sitio.Centro.y), Mathf.Max(45f, sitio.Radio + 20f));
        }
    }

    // Borra la niebla en un círculo con el borde suave
    private void Destapar(Vector3 centro, float radio)
    {
        int n = _nieblaTex.width;
        float pxPorMetro = n / _ladoMundo;
        Vector2 uv = Uv(centro);
        float cx = uv.x * n, cz = uv.y * n, r = radio * pxPorMetro, borde = Mathf.Max(2f, r * 0.35f);
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(cx + r));
        int z0 = Mathf.Max(0, Mathf.FloorToInt(cz - r)), z1 = Mathf.Min(n - 1, Mathf.CeilToInt(cz + r));

        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (z + 0.5f - cz) * (z + 0.5f - cz));
                if (d > r) continue;
                byte alfa = (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r - borde, r, d)));
                int i = z * n + x;
                if (alfa < _nieblaPix[i].a)
                {
                    _nieblaPix[i].a = alfa;
                    _nieblaSucia = true;
                }
            }
        }
    }

    // ---------------------------------------------------------------- mapa grande

    private void Abrir()
    {
        _vistaCentro = new Vector2(_coche.position.x, _coche.position.z);
        _vistaMetros = Mathf.Min(_metrosAlAbrir, _ladoMundo);
        _abierto = true;
        if (!_dibujado) CrearDibujos();
        _grande.SetActive(true);
        if (_pausarConMapa)
        {
            _escalaTiempo = Time.timeScale;
            Time.timeScale = 0f;
        }
        ActualizarMapaGrande();
    }

    private void Cerrar()
    {
        _abierto = false;
        _grande.SetActive(false);
        if (_pausarConMapa) Time.timeScale = _escalaTiempo > 0f ? _escalaTiempo : 1f;
    }

    private Vector2 Uv(Vector3 punto)
    {
        return new Vector2((punto.x - _centroMapa.x) / _ladoMundo + 0.5f, (punto.z - _centroMapa.z) / _ladoMundo + 0.5f);
    }

    private void ActualizarMapaGrande()
    {
        MoverVista(Time.unscaledDeltaTime);
        LeerMarca();
        if (_nieblaSucia)
        {
            _nieblaTex.SetPixels32(_nieblaPix);
            _nieblaTex.Apply();
            _nieblaSucia = false;
        }

        // El terreno entero, escalado y desplazado según el zoom
        float ppm = _ladoMapaGrande / _vistaMetros;
        Vector2 tam = Vector2.one * (_ladoMundo * ppm);
        Vector2 desplaz = -(_vistaCentro - new Vector2(_centroMapa.x, _centroMapa.z)) * ppm;
        foreach (RectTransform capa in new[] { _fondoGrande, _encimaGrande })
        {
            capa.sizeDelta = tam;
            capa.anchoredPosition = desplaz;
        }

        Vector2 mitad = tam * 0.5f;
        foreach (Dibujo dibujo in _dibujos)
        {
            bool ver = dibujo.Visible == null || dibujo.Visible();
            if (dibujo.Rect.gameObject.activeSelf != ver) dibujo.Rect.gameObject.SetActive(ver);
            if (!ver) continue;
            float tamano = Mathf.Clamp(ppm * dibujo.Metros, dibujo.Minimo, dibujo.Maximo);
            dibujo.Rect.sizeDelta = new Vector2(tamano, tamano);
            dibujo.Rect.anchoredPosition = Uv(dibujo.Punto) * tam - mitad + dibujo.Desfase * tamano;
        }

        _cocheGrande.anchoredPosition = Uv(_coche.position) * tam - mitad;
        _cocheGrande.localRotation = Quaternion.Euler(0f, 0f, -Rumbo());
        _baseGrande.rectTransform.anchoredPosition = Uv(_base) * tam - mitad;
        _marcaGrande.gameObject.SetActive(_hayMarca);
        if (_hayMarca) _marcaGrande.rectTransform.anchoredPosition = Uv(_marca) * tam - mitad;

        _rastroVistaGrande.Clear();
        foreach (Vector3 punto in _rastro)
            _rastroVistaGrande.Add(float.IsNaN(punto.x) ? new Vector2(float.NaN, float.NaN) : Uv(punto));
        _rastroVistaGrande.Add(Uv(_coche.position));
        _lineaGrande.SetVerticesDirty();
    }

    // Clic (sin arrastrar), A del mando o Intro: pone la marca (con el mando, en el centro). Repetir encima, X o Borrar: la quita
    private void LeerMarca()
    {
        Mouse raton = Mouse.current;
        float ppm = _ladoMapaGrande / _vistaMetros;

        if (raton != null)
        {
            if (raton.leftButton.wasPressedThisFrame) _ratonAlPulsar = raton.position.ReadValue();
            if (raton.leftButton.wasReleasedThisFrame && (raton.position.ReadValue() - _ratonAlPulsar).magnitude < 6f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_marcoGrande, raton.position.ReadValue(), null, out Vector2 local) &&
                _marcoGrande.rect.Contains(local))
            {
                Vector2 mundo = _vistaCentro + local / ppm;
                ClicEnMapa(new Vector3(mundo.x, 0f, mundo.y), 22f / ppm);
            }
        }
        if (Controles.Pulsado(Accion.Marcar)) ClicEnMapa(new Vector3(_vistaCentro.x, 0f, _vistaCentro.y), 22f / ppm);
        if (Controles.Pulsado(Accion.Quitar)) QuitarMarca();
    }

    private void ClicEnMapa(Vector3 punto, float cerca)
    {
        Vector3 d = punto - _marca;
        if (_hayMarca && new Vector2(d.x, d.z).magnitude < cerca) QuitarMarca();
        else PonerMarca(punto);
    }

    // Rueda del ratón, gatillos o Q/E para el zoom; arrastrar, stick izquierdo, WASD o flechas para moverse
    private void MoverVista(float dt)
    {
        Mouse raton = Mouse.current;
        Keyboard teclado = Keyboard.current;
        Gamepad mando = Gamepad.current;

        float zoom = 0f;
        Vector2 mover = Vector2.zero;

        if (raton != null)
        {
            zoom += raton.scroll.ReadValue().y * 0.0015f;
            if (raton.leftButton.isPressed)
            {
                float escala = _lienzoGrande != null ? _lienzoGrande.scaleFactor : 1f;
                mover -= raton.delta.ReadValue() * (_vistaMetros / (_ladoMapaGrande * escala));
            }
        }
        if (teclado != null)
        {
            if (teclado.eKey.isPressed || teclado.numpadPlusKey.isPressed) zoom += 2f * dt;
            if (teclado.qKey.isPressed || teclado.numpadMinusKey.isPressed) zoom -= 2f * dt;
            Vector2 dir = Vector2.zero;
            if (teclado.wKey.isPressed || teclado.upArrowKey.isPressed) dir.y += 1f;
            if (teclado.sKey.isPressed || teclado.downArrowKey.isPressed) dir.y -= 1f;
            if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed) dir.x += 1f;
            if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed) dir.x -= 1f;
            mover += dir * (_vistaMetros * 0.7f * dt);
        }
        if (mando != null)
        {
            zoom += (mando.rightTrigger.ReadValue() - mando.leftTrigger.ReadValue() + mando.rightStick.ReadValue().y) * 2f * dt;
            Vector2 stick = mando.leftStick.ReadValue();
            if (stick.sqrMagnitude > 0.02f) mover += stick * (_vistaMetros * 0.8f * dt);
        }

        _vistaMetros = Mathf.Clamp(_vistaMetros * Mathf.Exp(-zoom), Mathf.Min(_metrosMinimos, _ladoMundo), _ladoMundo);
        _vistaCentro += mover;

        float limite = (_ladoMundo - _vistaMetros) * 0.5f;
        _vistaCentro.x = Mathf.Clamp(_vistaCentro.x, _centroMapa.x - limite, _centroMapa.x + limite);
        _vistaCentro.y = Mathf.Clamp(_vistaCentro.y, _centroMapa.z - limite, _centroMapa.z + limite);
    }

    // ---------------------------------------------------------------- papel del mapa grande

    // Papel viejo con curvas de nivel a tinta: las alturas salen de la propia malla del terreno
    private void GenerarRelieve(TerrenoArena terreno)
    {
        MeshFilter filtro = terreno.GetComponent<MeshFilter>();
        Mesh malla = filtro != null ? filtro.sharedMesh : null;
        if (malla == null || malla.vertexCount < 6) return;

        Vector3[] vertices = malla.vertices;
        Bounds b = malla.bounds;
        int celdas = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(vertices.Length / 6f)));
        int g = celdas + 1;
        float paso = b.size.x / celdas;
        float[] alt = new float[g * g];
        foreach (Vector3 v in vertices)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((v.x - b.min.x) / paso), 0, celdas);
            int iz = Mathf.Clamp(Mathf.RoundToInt((v.z - b.min.z) / paso), 0, celdas);
            alt[iz * g + ix] = v.y;
        }

        // Pendiente con vecinos a dos celdas: borra la ondulación fina de la arena
        float[] gx = new float[g * g], gz = new float[g * g];
        for (int z = 0; z < g; z++)
        {
            for (int x = 0; x < g; x++)
            {
                int x0 = Mathf.Max(x - 2, 0), x1 = Mathf.Min(x + 2, celdas);
                int z0 = Mathf.Max(z - 2, 0), z1 = Mathf.Min(z + 2, celdas);
                gx[z * g + x] = (alt[z * g + x1] - alt[z * g + x0]) / ((x1 - x0) * paso);
                gz[z * g + x] = (alt[z1 * g + x] - alt[z0 * g + x]) / ((z1 - z0) * paso);
            }
        }

        int n = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.CeilToInt(b.size.x / Mathf.Max(0.1f, _metrosPorPixel))), 256, 2048);
        float[] h = new float[n * n];
        Color32[] pix = new Color32[n * n];

        float Muestra(float[] datos, float u, float w)
        {
            float fx = Mathf.Clamp(u * celdas, 0f, celdas), fz = Mathf.Clamp(w * celdas, 0f, celdas);
            int x0 = Mathf.Min((int)fx, celdas - 1), z0 = Mathf.Min((int)fz, celdas - 1);
            float tx = fx - x0, tz = fz - z0;
            float a = datos[z0 * g + x0] + (datos[z0 * g + x0 + 1] - datos[z0 * g + x0]) * tx;
            float c = datos[(z0 + 1) * g + x0] + (datos[(z0 + 1) * g + x0 + 1] - datos[(z0 + 1) * g + x0]) * tx;
            return a + (c - a) * tz;
        }

        Vector3 luz = new Vector3(-0.6f, 0.75f, 0.6f).normalized;   // del noroeste, como en los mapas de papel
        Color papel = _papel, tinta = DibujosMapa.Tinta, curvas = _tintaCurvas;
        float exagerar = _exagerarRelieve;
        float metros = b.size.x;
        float umbral = _pendienteRayado;

        Parallel.For(0, n, z =>
        {
            float w = (z + 0.5f) / n;
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                h[z * n + x] = Muestra(alt, u, w);
                float px = Muestra(gx, u, w), pz = Muestra(gz, u, w);

                // Las dunas, apenas insinuadas: el papel manda
                Vector3 normal = new Vector3(-px * exagerar, 1f, -pz * exagerar).normalized;
                float sol = Mathf.Clamp01(Vector3.Dot(normal, luz) / luz.y);
                float tono = Mathf.Lerp(0.93f, 1.02f, sol);

                // Manchas, grano y bordes gastados
                tono *= Mathf.Lerp(0.94f, 1.02f, Ruido(u * 9f, w * 9f) * 0.6f + Ruido(u * 31f + 7f, w * 31f) * 0.4f);
                tono *= 1f + (Azar(x, z) - 0.5f) * 0.04f;
                float borde = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(w - 0.5f)) * 2f;
                tono *= 1f - 0.12f * Mathf.SmoothStep(0.8f, 1f, borde);
                Color col = papel * tono;

                // Rayas cuesta abajo en las pendientes fuertes (cañones, caras de las dunas)
                float pendiente = Mathf.Sqrt(px * px + pz * pz);
                if (pendiente > umbral)
                {
                    float a = (u * -pz + w * px) / pendiente * metros;   // metros a lo largo de la curva
                    float fuerza = Mathf.InverseLerp(umbral, umbral * 2.2f, pendiente);
                    if (Mathf.Repeat(a / 4f, 1f) < 0.4f) col = Color.Lerp(col, tinta, 0.4f * fuerza);
                }
                col.a = 1f;
                pix[z * n + x] = col;
            }
        });

        if (_curvasCada > 0f)
        {
            float cada = _curvasCada;
            Parallel.For(0, n - 1, z =>
            {
                for (int x = 0; x < n - 1; x++)
                {
                    int i = z * n + x;
                    int banda = Mathf.FloorToInt(h[i] / cada);
                    int derecha = Mathf.FloorToInt(h[i + 1] / cada), arriba = Mathf.FloorToInt(h[i + n] / cada);
                    if (banda == derecha && banda == arriba) continue;
                    int cruzada = Mathf.Max(banda, Mathf.Max(derecha, arriba));
                    pix[i] = Color32.Lerp(pix[i], curvas, cruzada % 5 == 0 ? 0.6f : 0.3f);
                }
            });
        }

        _relieve = new Texture2D(n, n, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
            hideFlags = HideFlags.DontSave
        };
        _relieve.SetPixels32(pix);
        _relieve.Apply(true, true);
    }

    // Ruido suave de 0 a 1, sin llamar a Unity: se usa desde varios hilos
    private static float Ruido(float x, float y)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        float a = Azar(x0, y0) + (Azar(x0 + 1, y0) - Azar(x0, y0)) * tx;
        float c = Azar(x0, y0 + 1) + (Azar(x0 + 1, y0 + 1) - Azar(x0, y0 + 1)) * tx;
        return a + (c - a) * ty;
    }

    private static float Azar(int x, int y)
    {
        uint h = (uint)x * 374761393u + (uint)y * 668265263u;
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    // ---------------------------------------------------------------- dibujos del mapa grande

    // La tienda siempre; los hitos, en cuanto los ves; los camellos y los cañones, cuando pasas cerca
    private void CrearDibujos()
    {
        _dibujado = true;
        _letra = Resources.Load<Font>("UI_Tienda/Fuentes/CrimsonText-Italic");
        if (_letra == null) _letra = UiMinima.Fina;

        TiendaDestino tienda = FindFirstObjectByType<TiendaDestino>();
        Sprite dibujoTienda = tienda != null ? Guardar(DibujosMapa.Dibujar(tienda.gameObject, DibujosMapa.Vista.TresCuartos)) : null;
        if (dibujoTienda != null)
        {
            _baseGrande.gameObject.SetActive(false);   // el dibujo sustituye al icono
            NuevoDibujo(dibujoTienda, _base, 45f, 60f, 120f, Vector2.zero, null, "La tienda");
        }

        SitiosInteres sitios = SitiosInteres.Instancia;
        if (sitios == null) return;

        Sprite[] hitos = new Sprite[sitios.Hitos.Count];
        Sprite buitre = null, camello = null;
        bool hayBuitre = false, hayCamello = false;
        bool volteado = false;

        foreach (Sitio sitio in sitios.Sitios)
        {
            Vector3 punto = new Vector3(sitio.Centro.x, sitio.AlturaBase, sitio.Centro.y);
            switch (sitio.Tipo)
            {
                case TipoSitio.Hito:
                    ModeloHito modelo = sitios.Hitos[sitio.Variante];
                    if (hitos[sitio.Variante] == null)
                        hitos[sitio.Variante] = DibujarModelo(modelo.Prefab, () => ModelosProvisionales.Hito(modelo.Nombre), DibujosMapa.Vista.TresCuartos);
                    if (!hayBuitre)
                    {
                        buitre = DibujarModelo(sitios.PrefabBuitre, ModelosProvisionales.Buitre, DibujosMapa.Vista.Vuelo);
                        hayBuitre = true;
                    }

                    Sitio este = sitio;
                    Func<bool> visto = () => _hitosVistos.Contains(este);
                    if (hitos[sitio.Variante] != null)
                        NuevoDibujo(hitos[sitio.Variante], punto, 70f, 52f, 130f, Vector2.zero, visto, Nombre(modelo.Descripcion));
                    if (buitre != null)
                    {
                        // Un buitre encima, dando vueltas: como en el juego
                        RectTransform pajaro = NuevoDibujo(buitre, punto, 24f, 22f, 44f, new Vector2(volteado ? -1.4f : 1.4f, 1.5f), visto, null);
                        if (volteado) pajaro.localScale = new Vector3(-1f, 1f, 1f);
                        volteado = !volteado;
                    }
                    break;

                case TipoSitio.Camellos:
                    if (!hayCamello)
                    {
                        camello = DibujarModelo(sitios.PrefabCamello, ModelosProvisionales.Camello, DibujosMapa.Vista.Perfil);
                        hayCamello = true;
                    }
                    if (camello != null) NuevoDibujo(camello, punto, 40f, 38f, 84f, Vector2.zero, () => Descubierto(punto), null);
                    break;

                case TipoSitio.Canon:
                    NuevoDibujo(null, punto, 40f, 40f, 40f, Vector2.zero, () => Descubierto(punto), "Cañón");
                    break;
            }
        }
    }

    // El prefab si lo hay y, si no, el modelo provisional (que se borra en cuanto está dibujado)
    private Sprite DibujarModelo(GameObject prefab, Func<GameObject> provisional, DibujosMapa.Vista vista)
    {
        if (prefab != null) return Guardar(DibujosMapa.Dibujar(prefab, vista));
        GameObject modelo = provisional();
        Sprite sprite = Guardar(DibujosMapa.Dibujar(modelo, vista));
        DestroyImmediate(modelo);
        return sprite;
    }

    private Sprite Guardar(Sprite sprite)
    {
        if (sprite != null) _spritesDibujo.Add(sprite);
        return sprite;
    }

    // "un arco de roca" → "Arco de roca"
    private static string Nombre(string descripcion)
    {
        if (string.IsNullOrEmpty(descripcion)) return null;
        string texto = descripcion.Trim();
        foreach (string articulo in new[] { "un ", "una ", "el ", "la " })
        {
            if (texto.StartsWith(articulo, StringComparison.OrdinalIgnoreCase)) { texto = texto.Substring(articulo.Length); break; }
        }
        return texto.Length > 0 ? char.ToUpper(texto[0]) + texto.Substring(1) : null;
    }

    private RectTransform NuevoDibujo(Sprite sprite, Vector3 punto, float metros, float minimo, float maximo, Vector2 desfase,
                                      Func<bool> visible, string nombre)
    {
        RectTransform rect = Rect(nombre ?? (sprite != null ? sprite.name : "Dibujo"), _capaDibujos);
        Fijar(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * minimo);

        if (sprite != null)
        {
            Image imagen = rect.gameObject.AddComponent<Image>();
            imagen.sprite = sprite;
            imagen.preserveAspect = true;
            imagen.raycastTarget = false;
        }

        if (!string.IsNullOrEmpty(nombre))
        {
            // Nombre a mano, debajo del dibujo (o en el sitio, si no hay dibujo)
            Text texto = UiMinima.CrearTexto("Nombre", rect, nombre, 24, TextAnchor.UpperCenter, DibujosMapa.Tinta, _letra);
            texto.horizontalOverflow = HorizontalWrapMode.Overflow;
            texto.raycastTarget = false;
            Vector2 abajo = new Vector2(0.5f, sprite != null ? 0.12f : 0.5f);
            Fijar(texto.rectTransform, abajo, new Vector2(0.5f, sprite != null ? 1f : 0.5f), Vector2.zero, new Vector2(300f, 32f));
        }

        _dibujos.Add(new Dibujo { Rect = rect, Punto = punto, Metros = metros, Minimo = minimo, Maximo = maximo, Desfase = desfase, Visible = visible });
        return rect;
    }

    // ¿Ya has pasado por aquí? (lo que la niebla del mapa ya no tapa)
    private bool Descubierto(Vector3 punto)
    {
        if (!_descubrir || _nieblaPix == null) return true;
        int n = _nieblaTex.width;
        Vector2 uv = Uv(punto);
        int x = Mathf.Clamp((int)(uv.x * n), 0, n - 1), z = Mathf.Clamp((int)(uv.y * n), 0, n - 1);
        return _nieblaPix[z * n + x].a < 128;
    }

    // ---------------------------------------------------------------- construcción

    private Canvas Lienzo(string nombre, int orden)
    {
        GameObject objeto = new GameObject(nombre, typeof(Canvas), typeof(CanvasScaler));
        objeto.transform.SetParent(transform, false);
        Canvas canvas = objeto.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = orden;
        CanvasScaler escalador = objeto.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    private void ConstruirMapaGrande()
    {
        Canvas canvas = Lienzo("CanvasMapaGrande", 200);   // por encima de todo el HUD, brújula incluida
        _lienzoGrande = canvas;
        _grande = canvas.gameObject;
        float lado = _ladoMapaGrande;
        Vector2 centro = new Vector2(0.5f, 0.5f);

        Image velo = Imagen("Velo", canvas.transform, new Color(0.06f, 0.05f, 0.04f, 0.75f), null, Vector2.zero);
        Estirar(velo.rectTransform);
        velo.raycastTarget = true;

        Imagen("Sombra", canvas.transform, new Color(0f, 0f, 0f, 0.3f), null, new Vector2(lado + 12f, lado + 12f)).rectTransform.anchoredPosition = new Vector2(4f, -16f);

        // Ventana del mapa: recorta lo que se sale al hacer zoom
        RectTransform marco = Rect("Mapa", canvas.transform);
        Fijar(marco, centro, centro, new Vector2(0f, -10f), new Vector2(lado, lado));
        marco.gameObject.AddComponent<RectMask2D>();
        _marcoGrande = marco;

        // 1) Arena limpia (todo el terreno; se escala y se mueve con el zoom)
        _fondoGrande = Rect("Terreno", marco);
        Fijar(_fondoGrande, centro, centro, Vector2.zero, Vector2.one * lado);
        RawImage relieve = RawImagen("Relieve", _fondoGrande, _relieve);
        Estirar(relieve.rectTransform);
        if (_relieve == null) relieve.color = _papel;

        // 2) Encima: dibujos, rastro, base y coche (se mueven con el papel)
        _encimaGrande = Rect("Encima", marco);
        Fijar(_encimaGrande, centro, centro, Vector2.zero, Vector2.one * lado);
        // Lo que aún no has recorrido queda tapado por un velo de arena
        RawImage niebla = RawImagen("Niebla", _encimaGrande, _nieblaTex);
        Estirar(niebla.rectTransform);
        niebla.color = _colorNiebla;

        _capaDibujos = Rect("Dibujos", _encimaGrande);
        Estirar(_capaDibujos);

        _lineaGrande = Linea("Rastro", _encimaGrande, _rastroVistaGrande, _grosorRastro * 1.3f);
        _lineaGrande.color = _tintaRuta;

        _baseGrande = Imagen("Base", _encimaGrande, DibujosMapa.Tinta, MarcasMapa.SpriteDe(IconoMapa.Base), new Vector2(32f, 32f));

        _marcaGrande = Imagen("Marca", _encimaGrande, _colorMarca, MarcasMapa.SpriteDe(IconoMapa.Hito), new Vector2(34f, 34f));
        _marcaGrande.rectTransform.pivot = new Vector2(0.5f, 0.1f);   // la punta de la chincheta en el sitio
        ConSombra(_marcaGrande.gameObject);

        Image coche = Imagen("Coche", _encimaGrande, _tintaRuta, Sprites.Flecha, new Vector2(26f, 30f));
        coche.color = new Color(_tintaRuta.r, _tintaRuta.g, _tintaRuta.b, 1f);
        Outline contorno = coche.gameObject.AddComponent<Outline>();   // se lee sobre la tinta y sobre el papel
        contorno.effectColor = _papel;
        contorno.effectDistance = new Vector2(1.5f, -1.5f);
        _cocheGrande = coche.rectTransform;

        // Mira en el centro, para marcar con el mando
        Image mira = Imagen("Mira", marco, new Color(DibujosMapa.Tinta.r, DibujosMapa.Tinta.g, DibujosMapa.Tinta.b, 0.45f), Sprites.Anillo, new Vector2(18f, 18f));
        mira.raycastTarget = false;

        Imagen("Borde", canvas.transform, new Color(Claro.r, Claro.g, Claro.b, 0.85f), Sprites.Marco, new Vector2(lado + 6f, lado + 6f))
            .rectTransform.anchoredPosition = new Vector2(0f, -10f);

        Text norte = UiMinima.CrearTexto("Norte", canvas.transform, "n", 24, TextAnchor.LowerRight, Claro, UiMinima.Gruesa);
        Fijar(norte.rectTransform, centro, new Vector2(1f, 0f), new Vector2(lado * 0.5f, lado * 0.5f - 4f), new Vector2(60f, 40f));
        // Ayuda sin palabras: [rueda] ±   [arrastrar]   [clic] chincheta   [M] ✕ (con el mando, sus botones)
        FilaIconos ayuda = FilaIconos.Crear("Ayuda", canvas.transform, 30, TextAnchor.MiddleCenter, UiMinima.Tenue);
        ayuda.Colocar(centro, new Vector2(0f, -lado * 0.5f - 42f));
        ayuda.Poner(Accion.Zoom, "±     ", Accion.Mover, "     ", Accion.Marcar, IconoMapa.Hito, "     ", Accion.Mapa, Controles.Cruz);

        _grande.SetActive(false);
    }

    // ---------------------------------------------------------------- utilidades

    private LineaUI Linea(string nombre, Transform padre, List<Vector2> puntos, float grosor)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(CanvasRenderer), typeof(LineaUI));
        objeto.transform.SetParent(padre, false);
        LineaUI linea = objeto.GetComponent<LineaUI>();
        linea.Puntos = puntos;
        linea.Grosor = grosor;
        linea.color = _tintaRuta;
        linea.raycastTarget = false;
        Estirar(linea.rectTransform);
        return linea;
    }

    private static RectTransform Rect(string nombre, Transform padre)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform));
        objeto.transform.SetParent(padre, false);
        return (RectTransform)objeto.transform;
    }

    private static Image Imagen(string nombre, Transform padre, Color color, Sprite sprite, Vector2 tamano)
    {
        Image imagen = UiMinima.CrearImagen(nombre, padre, color, sprite);
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Fijar(imagen.rectTransform, centro, centro, Vector2.zero, tamano);
        return imagen;
    }

    private static RawImage RawImagen(string nombre, Transform padre, Texture textura)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(RawImage));
        objeto.transform.SetParent(padre, false);
        RawImage imagen = objeto.GetComponent<RawImage>();
        imagen.texture = textura;
        imagen.raycastTarget = false;
        return imagen;
    }

    private static void ConSombra(GameObject objeto)
    {
        Shadow sombra = objeto.AddComponent<Shadow>();
        sombra.effectColor = Sombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
    }

    private static void Fijar(RectTransform r, Vector2 ancla, Vector2 pivote, Vector2 posicion, Vector2 tamano)
    {
        r.anchorMin = ancla;
        r.anchorMax = ancla;
        r.pivot = pivote;
        r.anchoredPosition = posicion;
        r.sizeDelta = tamano;
    }

    private static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    // Anillo fino, marco y flecha, dibujados por código con bordes suaves
    private static class Sprites
    {
        private static Sprite _anillo, _flecha, _marco;

        // Borde cuadrado fino (3 px de 256)
        public static Sprite Marco => _marco != null ? _marco : (_marco = Crear(256, (x, y) =>
            Mathf.Min(Mathf.Min(x, 255f - x), Mathf.Min(y, 255f - y)) < 3f ? 1f : 0f));

        public static Sprite Anillo => _anillo != null ? _anillo : (_anillo = Crear(256, (x, y) =>
        {
            float d = Dist(x, y);
            return Mathf.Clamp01(127.5f - d + 0.5f) * Mathf.Clamp01(d - 123.5f + 0.5f);
        }));
        public static Sprite Flecha => _flecha != null ? _flecha : (_flecha = Crear(64, Punta));

        private static float Dist(float x, float y) => Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f));

        private static float Punta(float x, float y)
        {
            int dentro = 0;
            for (int i = 0; i < 16; i++)
            {
                float px = x + (i % 4 + 0.5f) / 4f - 0.5f, py = y + (i / 4 + 0.5f) / 4f - 0.5f;
                float cx = Mathf.Abs(px - 31.5f);
                bool triangulo = py >= 4f && py <= 60f && cx <= (60f - py) * 0.5f;
                bool muesca = py < 22f && cx < (22f - py) * 1.1f;
                if (triangulo && !muesca) dentro++;
            }
            return dentro / 16f;
        }

        private static Sprite Crear(int n, System.Func<float, float, float> alfa)
        {
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color32[] pix = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pix[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alfa(x, y)) * 255f));
            tex.SetPixels32(pix);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
