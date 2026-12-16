using System.Collections.Generic;
using UnityEngine;

// Camellos que pasean alrededor de un punto y salen corriendo cuando se acerca el coche.
// Se mueven con física: si los golpeas se apartan, pero no les pasa nada
public class ManadaCamellos : MonoBehaviour
{
    private const float RadioPaseo = 35f;        // m
    private const float VelocidadPaseo = 1.3f;   // m/s
    private const float VelocidadHuida = 9f;
    private const float DistanciaSusto = 30f;    // m al coche
    private const float SegundosHuida = 3f;
    private const float Masa = 350f;

    private class Camello
    {
        public Rigidbody Cuerpo;
        public ModeloPiezas Piezas;
        public Vector3 Destino;
        public float Espera;       // s parado antes de volver a andar
        public float Huida;        // s que le quedan corriendo
        public float Fase;         // del paso
        public float Ritmo;        // 0 parado, 1 corriendo
    }

    private readonly List<Camello> _camellos = new List<Camello>();

    public void Crear(GameObject prefab, int cantidad)
    {
        for (int i = 0; i < cantidad; i++)
        {
            Vector3 punto = PuntoCerca(12f);
            GameObject objeto = ModeloPiezas.Crear(prefab, ModelosProvisionales.Camello, punto + Vector3.up * 0.1f,
                                                   Quaternion.Euler(0f, Random.value * 360f, 0f), transform);
            bool cria = i == cantidad - 1 && cantidad > 3;
            objeto.transform.localScale *= cria ? 0.65f : Random.Range(0.95f, 1.15f);

            // Baja hasta el suelo, para que el coche no pase entre las patas
            CapsuleCollider zona = objeto.AddComponent<CapsuleCollider>();
            zona.center = new Vector3(0f, 0.9f, 0.1f);
            zona.radius = 0.9f;
            zona.height = 2.6f;
            zona.direction = 2;   // a lo largo del cuerpo

            Rigidbody cuerpo = objeto.AddComponent<Rigidbody>();
            cuerpo.mass = Masa;
            cuerpo.freezeRotation = true;
            cuerpo.interpolation = RigidbodyInterpolation.Interpolate;

            ModeloPiezas piezas = new ModeloPiezas(objeto.transform);
            piezas.Mostrar("Montura", i == 0);

            _camellos.Add(new Camello
            {
                Cuerpo = cuerpo,
                Piezas = piezas,
                Destino = punto,
                Espera = Random.Range(0f, 6f),
                Fase = Random.value * 6f
            });
        }
    }

    private void FixedUpdate()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null) return;
        foreach (Camello camello in _camellos) Mover(camello, coche);
    }

    private void Mover(Camello c, Rigidbody coche)
    {
        float dt = Time.fixedDeltaTime;
        Vector3 posicion = c.Cuerpo.position;
        Vector3 delCoche = posicion - coche.position;
        delCoche.y = 0f;

        bool seAcerca = coche.linearVelocity.sqrMagnitude > 9f;
        if (seAcerca && delCoche.sqrMagnitude < DistanciaSusto * DistanciaSusto) c.Huida = SegundosHuida;
        c.Huida -= dt;

        Vector3 deseada = Vector3.zero;
        if (c.Huida > 0f)
        {
            // Hacia fuera y apartándose de la trayectoria del coche
            Vector3 marcha = coche.linearVelocity;
            marcha.y = 0f;
            Vector3 lado = delCoche - Vector3.Project(delCoche, marcha);
            deseada = (delCoche.normalized * 0.6f + lado.normalized).normalized * VelocidadHuida;
            c.Destino = posicion;
        }
        else
        {
            Vector3 camino = c.Destino - posicion;
            camino.y = 0f;
            if (camino.sqrMagnitude > 4f)
            {
                deseada = camino.normalized * VelocidadPaseo;
            }
            else
            {
                c.Espera -= dt;
                if (c.Espera <= 0f)
                {
                    c.Espera = Random.Range(3f, 10f);
                    c.Destino = PuntoCerca(RadioPaseo);
                }
            }
        }

        // Se cambia la velocidad poco a poco: así un golpe del coche todavía lo empuja
        Vector3 velocidad = c.Cuerpo.linearVelocity;
        Vector3 plana = Vector3.MoveTowards(new Vector3(velocidad.x, 0f, velocidad.z), deseada, 14f * dt);
        c.Cuerpo.linearVelocity = new Vector3(plana.x, velocidad.y, plana.z);

        if (deseada.sqrMagnitude > 0.1f)
        {
            float giroMaximo = (c.Huida > 0f ? 260f : 70f) * dt;
            c.Cuerpo.MoveRotation(Quaternion.RotateTowards(c.Cuerpo.rotation, Quaternion.LookRotation(deseada), giroMaximo));
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        foreach (Camello c in _camellos)
        {
            Vector3 v = c.Cuerpo.linearVelocity;
            float rapidez = new Vector2(v.x, v.z).magnitude;
            c.Ritmo = Mathf.Lerp(c.Ritmo, Mathf.Clamp01(rapidez / VelocidadHuida), 1f - Mathf.Exp(-6f * dt));
            c.Fase += Mathf.Min(rapidez, VelocidadHuida) * Mathf.Lerp(2.4f, 1.5f, c.Ritmo) * dt;

            // Los camellos mueven casi a la vez las dos patas del mismo lado
            float andando = Mathf.Clamp01(rapidez / 0.6f);
            float zancada = Mathf.Lerp(20f, 38f, c.Ritmo) * andando;
            MoverPata(c, "_DI", 0f, zancada);
            MoverPata(c, "_TI", 0.5f, zancada);
            MoverPata(c, "_DD", Mathf.PI, zancada);
            MoverPata(c, "_TD", Mathf.PI + 0.5f, zancada);

            float paso = Mathf.Sin(c.Fase * 2f);
            c.Piezas.Girar("Cuerpo", Vector3.forward, Mathf.Sin(c.Fase) * 3f * andando);
            c.Piezas.Girar("Cuello", Vector3.right, paso * 5f * andando + c.Ritmo * 22f);
            c.Piezas.Girar("Cabeza", Vector3.right, -paso * 4f * andando - c.Ritmo * 12f);
            c.Piezas.Girar("Cola", Vector3.forward, Mathf.Sin(Time.time * 3f + c.Espera) * 14f);
        }
    }

    // Un giro positivo lleva la pata hacia atrás. La rodilla se dobla cuando la pata vuelve hacia delante
    private static void MoverPata(Camello c, string cual, float desfase, float zancada)
    {
        float t = c.Fase + desfase;
        c.Piezas.Girar("Pata" + cual, Vector3.right, Mathf.Sin(t) * zancada);
        c.Piezas.Girar("Bajo" + cual, Vector3.right, Mathf.Max(0f, -Mathf.Cos(t)) * zancada * 1.2f);
    }

    private Vector3 PuntoCerca(float radio)
    {
        Vector2 azar = Random.insideUnitCircle * radio;
        Vector3 punto = transform.position + new Vector3(azar.x, 0f, azar.y);
        return SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe) ? golpe.point : punto;
    }
}
