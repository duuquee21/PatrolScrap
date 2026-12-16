using System;
using UnityEngine;

// Aro en el suelo: si el coche se para dentro el tiempo justo, avisa. Es el mismo gesto que volver a la base.
// Lo usan las personas que esperan y los coches averiados
public class AroParada : MonoBehaviour
{
    private const int Segmentos = 48;
    private const float VelocidadParado = 1.5f;   // m/s
    private const float Grosor = 0.35f;
    private const float Altura = 0.15f;
    private const float DistanciaVisible = 120f;

    private static readonly Color Libre = new Color(0.95f, 0.62f, 0.18f, 0.75f);
    private static readonly Color Ocupado = new Color(0.7f, 0.7f, 0.7f, 0.3f);
    private static readonly Color Relleno = new Color(0.62f, 0.86f, 0.45f, 1f);

    private float _radio;
    private float _segundos;
    private Func<bool> _permitido;
    private LineRenderer _aro, _progreso;
    private readonly Vector3[] _puntos = new Vector3[Segmentos + 1];
    private float _tiempo;
    private bool _visible = true;

    public event Action Completado;

    // permitido: si devuelve false el aro sale gris y no hace nada (por ejemplo, ya llevas a alguien)
    public void Configurar(float radio, float segundos, Func<bool> permitido)
    {
        _radio = radio;
        _segundos = segundos;
        _permitido = permitido;
        _aro = CrearLinea("Aro", Grosor);
        _progreso = CrearLinea("Progreso", Grosor * 2f);
        Recolocar();
    }

    // Hay que llamarla si el objeto cambia de sitio
    public void Recolocar()
    {
        for (int i = 0; i <= Segmentos; i++)
        {
            float angulo = i / (float)Segmentos * Mathf.PI * 2f;
            Vector3 punto = transform.position + new Vector3(Mathf.Sin(angulo) * _radio, 0f, Mathf.Cos(angulo) * _radio);
            if (SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) punto = golpe.point;
            _puntos[i] = punto + Vector3.up * Altura;
        }
        _aro.positionCount = Segmentos + 1;
        _aro.SetPositions(_puntos);
        _progreso.positionCount = 0;
        _tiempo = 0f;
    }

    public void Mostrar(bool visible)
    {
        _visible = visible;
        _tiempo = 0f;
        if (!visible) _aro.enabled = _progreso.enabled = false;
    }

    private void Update()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null || _aro == null) return;

        Vector3 diferencia = coche.position - transform.position;
        diferencia.y = 0f;
        float distancia = diferencia.magnitude;

        bool cerca = _visible && distancia < DistanciaVisible;
        _aro.enabled = cerca;
        _progreso.enabled = cerca;
        if (!cerca) return;

        bool permitido = _permitido == null || _permitido();
        _aro.startColor = _aro.endColor = permitido ? Libre : Ocupado;

        bool parado = permitido && distancia <= _radio && coche.linearVelocity.magnitude < VelocidadParado;
        _tiempo = parado ? _tiempo + Time.deltaTime : Mathf.Max(0f, _tiempo - Time.deltaTime * 3f);

        int cuantos = Mathf.CeilToInt(Mathf.Clamp01(_tiempo / _segundos) * (Segmentos + 1));
        if (cuantos < 2) cuantos = 0;
        if (_progreso.positionCount != cuantos)
        {
            _progreso.positionCount = cuantos;
            for (int i = 0; i < cuantos; i++) _progreso.SetPosition(i, _puntos[i]);
        }

        if (_tiempo < _segundos) return;
        _tiempo = 0f;
        Completado?.Invoke();
    }

    private LineRenderer CrearLinea(string nombre, float grosor)
    {
        GameObject objeto = new GameObject(nombre);
        objeto.transform.SetParent(transform, false);

        LineRenderer linea = objeto.AddComponent<LineRenderer>();
        linea.sharedMaterial = Efectos.Material;
        linea.widthMultiplier = grosor;
        linea.startColor = linea.endColor = Relleno;
        linea.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        linea.receiveShadows = false;
        return linea;
    }
}
