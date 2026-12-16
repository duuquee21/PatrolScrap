using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[Serializable]
public class AjustesTornado
{
    public float Velocidad = 7f;              // m/s: más lento que el coche, se puede huir
    public float Alcance = 28f;               // m a los que empieza a tirar
    public float Nucleo = 5f;                 // m: dentro, te levanta
    public float Atraccion = 7f;              // m/s² hacia el centro, junto al núcleo
    public float Remolino = 6f;               // m/s² de lado
    public float Lanzamiento = 9f;            // m/s hacia arriba al llegar al centro
    public Vector2Int PiezasQueRoba = new Vector2Int(1, 3);
    public float DistanciaBase = 130f;        // m que no se acerca a la base
    public Color Arena = new Color(0.86f, 0.70f, 0.46f, 0.55f);
}

// Un tornado de arena: embudo de franjas que giran, polvo en la base y fuerza sobre el coche
public class Tornado : MonoBehaviour
{
    private const int Franjas = 9;
    private const int Lados = 20;
    private const float Altura = 20f;
    private const float DistanciaVisible = 700f;
    private const float EsperaTrasLanzar = 6f;    // s sin volver a levantar el coche

    private static Mesh _malla;
    private static Material _material;

    private AjustesTornado _ajustes;
    private Bounds _limites;
    private Vector3 _base;
    private Vector3 _destino;
    private float _fase;
    private float _sinFuerzaHasta;
    private float _proximoAviso;
    private Transform _visual;
    private readonly Transform[] _franjas = new Transform[Franjas];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        _malla = null;
        _material = null;
    }

    public void Configurar(AjustesTornado ajustes, Bounds limites, Vector3 basePosicion)
    {
        _ajustes = ajustes;
        _limites = limites;
        _base = basePosicion;
        _fase = Random.value * 100f;

        transform.position = PuntoAlAzar();
        _destino = PuntoAlAzar();
        Construir();
    }

    // ---------- Recorrido ----------

    private Vector3 PuntoAlAzar()
    {
        Vector3 punto = _limites.center;
        for (int i = 0; i < 30; i++)
        {
            punto = new Vector3(Random.Range(_limites.min.x + 80f, _limites.max.x - 80f), 0f, Random.Range(_limites.min.z + 80f, _limites.max.z - 80f));
            if (DeLaBase(punto).magnitude > _ajustes.DistanciaBase + 150f) break;
        }
        return SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe) ? golpe.point : punto;
    }

    private Vector3 DeLaBase(Vector3 punto)
    {
        Vector3 d = punto - _base;
        d.y = 0f;
        return d;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        Vector3 posicion = transform.position;
        Vector3 camino = _destino - posicion;
        camino.y = 0f;
        if (camino.magnitude < 15f) _destino = PuntoAlAzar();

        // Zigzaguea, y si se acerca a la base la rodea
        Vector3 rumbo = camino.normalized;
        Vector3 lado = Vector3.Cross(Vector3.up, rumbo);
        rumbo += lado * ((Mathf.PerlinNoise(Time.time * 0.15f, _fase) - 0.5f) * 2.2f);
        Vector3 deLaBase = DeLaBase(posicion);
        float cerca = 1f - Mathf.Clamp01((deLaBase.magnitude - _ajustes.DistanciaBase) / 60f);
        rumbo += deLaBase.normalized * (cerca * 3f);
        rumbo.y = 0f;

        posicion += rumbo.normalized * (_ajustes.Velocidad * dt);
        if (SitiosInteres.Suelo(posicion.x, posicion.z, out RaycastHit golpe)) posicion.y = golpe.point.y;
        transform.position = posicion;

        Rigidbody coche = SitiosInteres.Coche;
        bool visible = coche != null && (coche.position - posicion).sqrMagnitude < DistanciaVisible * DistanciaVisible;
        if (_visual.gameObject.activeSelf != visible) _visual.gameObject.SetActive(visible);
        if (visible) Girar();
    }

    // Cada franja gira a su ritmo y se balancea más cuanto más arriba: el embudo se retuerce
    private void Girar()
    {
        for (int i = 0; i < Franjas; i++)
        {
            float k = i / (float)(Franjas - 1);
            float t = Time.time * 1.3f + _fase - k * 2.4f;
            float vaiven = 2.2f * k * k;
            _franjas[i].localPosition = new Vector3(Mathf.Sin(t) * vaiven, k * Altura * 0.9f, Mathf.Cos(t * 0.8f) * vaiven);
            _franjas[i].localRotation = Quaternion.Euler(0f, Time.time * Mathf.Lerp(-520f, -230f, k) + i * 47f, 0f);
        }
    }

    // ---------- Efecto sobre el coche ----------

    private void FixedUpdate()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null || _ajustes == null || Time.time < _sinFuerzaHasta) return;
        if (SitiosInteres.Salida != null && !SitiosInteres.Salida.Explorando) return;

        Vector3 hacia = transform.position - coche.worldCenterOfMass;
        float altura = -hacia.y;
        hacia.y = 0f;
        float distancia = hacia.magnitude;
        if (distancia > _ajustes.Alcance || altura > Altura) return;

        if (Time.time > _proximoAviso)
        {
            SitiosInteres.Avisar("¡tornado!", UiMinima.Rojo);
            _proximoAviso = Time.time + 20f;
        }

        if (distancia < _ajustes.Nucleo)
        {
            Lanzar(coche, hacia);
            return;
        }

        // Más fuerte cuanto más cerca. El remolino va en el mismo sentido en que gira el embudo
        float k = 1f - Mathf.InverseLerp(_ajustes.Nucleo, _ajustes.Alcance, distancia);
        Vector3 centro = hacia / distancia;
        Vector3 lado = Vector3.Cross(Vector3.up, centro);
        coche.AddForce((centro * _ajustes.Atraccion + lado * _ajustes.Remolino) * (k * k), ForceMode.Acceleration);
    }

    private void Lanzar(Rigidbody coche, Vector3 hacia)
    {
        _sinFuerzaHasta = Time.time + EsperaTrasLanzar;

        // Hacia arriba y hacia fuera, dando vueltas en plano: así es raro que caiga del revés
        Vector3 fuera = hacia.sqrMagnitude > 0.25f ? -hacia.normalized : coche.transform.forward;
        Vector3 velocidad = coche.linearVelocity * 0.35f + fuera * 6f;
        velocidad.y = _ajustes.Lanzamiento;
        coche.linearVelocity = velocidad;
        coche.angularVelocity = coche.transform.up * (Random.value < 0.5f ? -6f : 6f);

        if (coche.TryGetComponent(out VibracionMando vibracion)) vibracion.Golpe(1f);
        RobarPiezas(coche);
    }

    // Salen volando del maletero, pero se pueden volver a recoger
    private void RobarPiezas(Rigidbody coche)
    {
        if (!coche.TryGetComponent(out InventarioCoche inventario)) return;

        int cantidad = Random.Range(_ajustes.PiezasQueRoba.x, _ajustes.PiezasQueRoba.y + 1);
        int robadas = 0;
        for (int i = 0; i < cantidad; i++)
        {
            List<KeyValuePair<MaterialChatarra, int>> carga = inventario.Instantanea();
            if (carga.Count == 0) break;
            MaterialChatarra tipo = carga[Random.Range(0, carga.Count)].Key;
            if (!inventario.TryQuitar(tipo, 1)) continue;
            SitiosInteres.Instancia.SoltarPieza(tipo, coche.position + Vector3.up * 1.5f, 8f);
            robadas++;
        }
        if (robadas > 0) SitiosInteres.Avisar(robadas == 1 ? "has perdido una pieza" : "has perdido " + robadas + " piezas", UiMinima.Rojo);
    }

    // ---------- Aspecto ----------

    private void Construir()
    {
        _visual = new GameObject("Embudo").transform;
        _visual.SetParent(transform, false);

        if (_malla == null) _malla = CrearFranja();
        if (_material == null) _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = CrearVetas() };

        MaterialPropertyBlock tinte = new MaterialPropertyBlock();
        for (int i = 0; i < Franjas; i++)
        {
            float k = i / (float)(Franjas - 1);
            GameObject objeto = new GameObject("Franja", typeof(MeshFilter), typeof(MeshRenderer));
            objeto.transform.SetParent(_visual, false);

            // De 1,3 m de radio abajo a 7 m arriba
            float radio = Mathf.Lerp(1.3f, 7f, Mathf.Pow(k, 1.4f));
            objeto.transform.localScale = new Vector3(radio, Altura / Franjas * 1.7f, radio);

            objeto.GetComponent<MeshFilter>().sharedMesh = _malla;
            MeshRenderer render = objeto.GetComponent<MeshRenderer>();
            render.sharedMaterial = _material;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;

            Color color = _ajustes.Arena;
            color.a *= Mathf.Lerp(1f, 0.45f, k);
            tinte.SetColor("_Color", color);
            tinte.SetColor("_RendererColor", Color.white);
            render.SetPropertyBlock(tinte);
            _franjas[i] = objeto.transform;
        }

        Color polvo = _ajustes.Arena;
        Efectos.Humo(_visual, Vector3.zero, polvo, 45f, 1.6f, 3.5f, 3.2f, 3f);
        Girar();
    }

    // Tronco de cono abierto, de 1 de alto y radio 1 en el centro
    private static Mesh CrearFranja()
    {
        Vector3[] vertices = new Vector3[(Lados + 1) * 2];
        Vector2[] uvs = new Vector2[vertices.Length];
        Color[] colores = new Color[vertices.Length];
        int[] indices = new int[Lados * 6];

        for (int i = 0; i <= Lados; i++)
        {
            float u = i / (float)Lados;
            Vector3 lado = new Vector3(Mathf.Cos(u * Mathf.PI * 2f), 0f, Mathf.Sin(u * Mathf.PI * 2f));
            vertices[i * 2] = lado * 0.85f;
            vertices[i * 2 + 1] = lado * 1.15f + Vector3.up;
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
            colores[i * 2] = colores[i * 2 + 1] = Color.white;
        }

        for (int i = 0; i < Lados; i++)
        {
            int v = i * 2, t = i * 6;
            indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
            indices[t + 3] = v + 2; indices[t + 4] = v + 1; indices[t + 5] = v + 3;
        }

        Mesh malla = new Mesh { name = "FranjaTornado" };
        malla.vertices = vertices;
        malla.uv = uvs;
        malla.colors = colores;
        malla.triangles = indices;
        malla.RecalculateBounds();
        return malla;
    }

    // Vetas inclinadas de arena, que se apagan arriba y abajo para que las franjas se fundan entre sí
    private static Texture2D CrearVetas()
    {
        const int ancho = 128, alto = 32;
        Texture2D textura = new Texture2D(ancho, alto, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
        Color32[] pixeles = new Color32[ancho * alto];

        for (int y = 0; y < alto; y++)
        {
            float v = y / (float)(alto - 1);
            float borde = Mathf.Sin(v * Mathf.PI);
            for (int x = 0; x < ancho; x++)
            {
                // Ondas con un número entero de vueltas: la textura casa consigo misma
                float a = (x / (float)ancho + v * 0.35f) * Mathf.PI * 2f;
                float veta = 0.5f + 0.22f * Mathf.Sin(a * 3f) + 0.18f * Mathf.Sin(a * 7f + 1.3f) + 0.10f * Mathf.Sin(a * 13f + 4f);
                pixeles[y * ancho + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(veta * 1.3f - 0.1f) * borde * 255f));
            }
        }

        textura.SetPixels32(pixeles);
        textura.Apply();
        return textura;
    }
}
