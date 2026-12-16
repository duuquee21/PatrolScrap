using System.Collections.Generic;
using UnityEngine;

// Buitres que dan vueltas sobre un sitio, bajos para que los vea la cámara. Algunos esperan en el suelo
// y levantan el vuelo cuando llega el coche
public class Bandada : MonoBehaviour
{
    private const float DistanciaSusto = 32f;    // m
    private const float Velocidad = 8f;          // m/s volando
    private const float AlturaPosado = 0.45f;    // m del centro del cuerpo al suelo

    private class Buitre
    {
        public Transform Objeto;
        public ModeloPiezas Piezas;
        public bool Posado;
        public float Angulo;       // en la vuelta
        public float Radio;
        public float Altura;       // sobre el suelo del sitio
        public int Sentido;
        public Vector3 Velocidad;
        public float Fase;
        public float Reaccion;     // s que tarda en asustarse
    }

    private readonly List<Buitre> _buitres = new List<Buitre>();

    public void Crear(GameObject prefab, int volando, int posados, float radioMinimo)
    {
        for (int i = 0; i < volando + posados; i++)
        {
            Buitre b = new Buitre
            {
                Posado = i >= volando,
                Angulo = Random.value * Mathf.PI * 2f,
                Radio = radioMinimo + Random.Range(0f, 9f),
                Altura = Random.Range(5f, 9f),
                Sentido = Random.value < 0.5f ? 1 : -1,
                Fase = Random.value * 10f,
                Reaccion = Random.Range(0f, 0.5f)
            };

            Vector3 punto = PuntoDeVuelo(b);
            if (b.Posado)
            {
                Vector3 lado = new Vector3(Mathf.Cos(b.Angulo), 0f, Mathf.Sin(b.Angulo));
                punto = transform.position + lado * (radioMinimo + Random.Range(1f, 4f));
                if (SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe)) punto = golpe.point;
                punto += Vector3.up * AlturaPosado;
            }

            GameObject objeto = ModeloPiezas.Crear(prefab, ModelosProvisionales.Buitre, punto,
                                                   Quaternion.Euler(0f, Random.value * 360f, 0f), transform);
            objeto.transform.localScale *= Random.Range(1.1f, 1.4f);   // algo grandes: se ven desde 40 m
            b.Objeto = objeto.transform;
            b.Piezas = new ModeloPiezas(objeto.transform);
            _buitres.Add(b);
        }
    }

    private Vector3 PuntoDeVuelo(Buitre b)
    {
        return transform.position + new Vector3(Mathf.Cos(b.Angulo) * b.Radio, b.Altura, Mathf.Sin(b.Angulo) * b.Radio);
    }

    private void Update()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null) return;

        foreach (Buitre b in _buitres)
        {
            if (b.Posado) Esperar(b, coche, Time.deltaTime);
            else Volar(b, Time.deltaTime);
        }
    }

    private void Esperar(Buitre b, Rigidbody coche, float dt)
    {
        // Alas pegadas al cuerpo, y de vez en cuando picotea
        PonerAlas(b, -70f, -15f);
        float t = Time.time * 0.7f + b.Fase;
        b.Piezas.Girar("Cabeza", Vector3.right, Mathf.Max(0f, Mathf.Sin(t)) * 45f + Mathf.Sin(t * 5f) * 6f);

        if ((b.Objeto.position - coche.position).sqrMagnitude > DistanciaSusto * DistanciaSusto) return;
        b.Reaccion -= dt;
        if (b.Reaccion > 0f) return;

        b.Posado = false;
        Vector3 huida = b.Objeto.position - coche.position;
        huida.y = 0f;
        b.Velocidad = huida.normalized * 5f + Vector3.up * 5f;
        b.Piezas.Girar("Cabeza", Vector3.right, 0f);
    }

    private void Volar(Buitre b, float dt)
    {
        // Persigue un punto que da vueltas: si viene del suelo, se une a la bandada sin saltos
        b.Angulo += b.Sentido * Velocidad / b.Radio * dt;
        Vector3 deseada = Vector3.ClampMagnitude((PuntoDeVuelo(b) - b.Objeto.position) * 1.5f, Velocidad * 1.5f);
        b.Velocidad = Vector3.Lerp(b.Velocidad, deseada, 1f - Mathf.Exp(-2.5f * dt));
        b.Objeto.position += b.Velocidad * dt;

        Vector3 plana = new Vector3(b.Velocidad.x, 0f, b.Velocidad.z);
        if (plana.sqrMagnitude > 0.5f)
        {
            float cabeceo = -Mathf.Clamp(b.Velocidad.y * 5f, -25f, 35f);
            float alabeo = b.Sentido * 18f;   // inclinado hacia dentro de la vuelta
            Quaternion giro = Quaternion.LookRotation(plana) * Quaternion.Euler(cabeceo, 0f, alabeo);
            b.Objeto.rotation = Quaternion.Slerp(b.Objeto.rotation, giro, 1f - Mathf.Exp(-5f * dt));
        }

        // Planea casi siempre; bate las alas a ratos y cuando sube
        bool bate = b.Velocidad.y > 1f || Mathf.Sin(Time.time * 0.5f + b.Fase) > 0.55f;
        float t = Time.time * 8f + b.Fase;
        PonerAlas(b, bate ? Mathf.Sin(t) * 34f : 8f, bate ? Mathf.Sin(t - 0.9f) * 28f : 6f);
    }

    // Grados hacia arriba del ala y de su punta
    private static void PonerAlas(Buitre b, float ala, float punta)
    {
        b.Piezas.Girar("Ala_D", Vector3.forward, ala);
        b.Piezas.Girar("Ala_I", Vector3.forward, -ala);
        b.Piezas.Girar("PuntaAla_D", Vector3.forward, punta);
        b.Piezas.Girar("PuntaAla_I", Vector3.forward, -punta);
    }
}
