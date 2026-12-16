using System;
using System.Collections.Generic;
using UnityEngine;

public enum TipoSitio { SaltoDuna, Canon, Hito, Camellos, Averiado, Persona }

// Cuántos sitios hay de cada tipo y cómo se reparten. Se edita en el Inspector de SitiosInteres
[Serializable]
public class AjustesReparto
{
    public int Semilla = 7;                  // cambia el número, cambia el reparto
    [Min(0)] public int SaltosDuna = 14;
    [Min(0)] public int Canones = 6;
    [Min(0)] public int Hitos = 12;
    [Min(0)] public int Camellos = 7;
    [Min(0)] public int Averiados = 7;
    [Min(0)] public int Personas = 9;
    [Min(0f)] public float Separacion = 20f;         // m de aire entre un sitio y otro, además de su tamaño
    [Min(0f)] public float MargenBorde = 60f;        // m sin sitios junto al borde del mapa
    [Min(0f)] public float DistanciaBase = 60f;      // m libres alrededor de la base, además del tamaño del sitio
    [Min(0f)] public float CercaDeBase = 380f;       // m: el primero de cada tipo siempre sale más cerca que esto
}

public class Sitio
{
    public TipoSitio Tipo;
    public int Variante;          // qué hito es
    public Vector2 Centro;        // X y Z del mundo
    public Vector2 Direccion;     // solo saltos: hacia dónde se salta
    public float Radio;           // m que ocupa, para separarlo de los demás
    public float AlturaBase;      // altura del terreno llano sobre el que se construye

    public bool EsSalto => Tipo == TipoSitio.SaltoDuna || Tipo == TipoSitio.Canon;

    // ¿Cae aquí algo de este radio? En los saltos es un pasillo: la carrera, el salto y la caída
    public bool Ocupa(float x, float z, float radio)
    {
        float dx = x - Centro.x;
        float dz = z - Centro.y;

        if (!EsSalto)
        {
            float minima = Radio + radio;
            return dx * dx + dz * dz < minima * minima;
        }

        float u = dx * Direccion.x + dz * Direccion.y;
        float v = dx * -Direccion.y + dz * Direccion.x;
        return Math.Abs(u) < Radio + radio && Math.Abs(v) < SaltoTerreno.MedioAncho + SaltoTerreno.Caida + 2f + radio;
    }
}

// Decide dónde va cada sitio. Solo hace cuentas: no crea nada en la escena.
// Con la misma semilla y el mismo terreno sale siempre el mismo mapa
public static class RepartoSitios
{
    private const int Intentos = 500;

    // altura: la del terreno sin sitios. rejilla: un vértice del terreno y el tamaño de su celda
    public static List<Sitio> Calcular(AjustesReparto ajustes, Vector2 centroMapa, float mitad, Vector2 centroBase,
                                       Vector2 rejilla, float celda, int variantesHito, Func<float, float, float> altura)
    {
        List<Sitio> sitios = new List<Sitio>();
        System.Random azar = new System.Random(ajustes.Semilla);

        // Primero los que más terreno llano necesitan
        Colocar(TipoSitio.Canon, ajustes.Canones, 92f);
        Colocar(TipoSitio.SaltoDuna, ajustes.SaltosDuna, 80f);
        Colocar(TipoSitio.Hito, variantesHito > 0 ? ajustes.Hitos : 0, 32f);
        Colocar(TipoSitio.Camellos, ajustes.Camellos, 26f);
        Colocar(TipoSitio.Averiado, ajustes.Averiados, 14f);
        Colocar(TipoSitio.Persona, ajustes.Personas, 10f);
        return sitios;

        void Colocar(TipoSitio tipo, int cantidad, float radio)
        {
            for (int i = 0; i < cantidad; i++)
            {
                Sitio sitio = Buscar(tipo, radio, i == 0);
                if (sitio == null) continue;   // no cabe: mejor uno menos que uno encima de otro
                sitio.Variante = variantesHito > 0 ? i % variantesHito : 0;
                sitios.Add(sitio);
            }
        }

        Sitio Buscar(TipoSitio tipo, float radio, bool cerca)
        {
            float minimaBase = ajustes.DistanciaBase + radio;
            float limite = mitad - ajustes.MargenBorde - radio;

            for (int intento = 0; intento < Intentos; intento++)
            {
                Vector2 punto = cerca ? EnAnillo(minimaBase, Mathf.Max(minimaBase + 40f, ajustes.CercaDeBase)) : EnMapa(limite, minimaBase);

                Sitio sitio = new Sitio { Tipo = tipo, Centro = punto, Radio = radio, Direccion = Direcciones[azar.Next(4)] };
                if (sitio.EsSalto)
                {
                    // Sobre un vértice de la rejilla: así el borde del salto sale recto
                    sitio.Centro = new Vector2(Ajustar(punto.x, rejilla.x), Ajustar(punto.y, rejilla.y));
                }

                if (Mathf.Abs(sitio.Centro.x - centroMapa.x) > limite || Mathf.Abs(sitio.Centro.y - centroMapa.y) > limite) continue;
                if ((sitio.Centro - centroBase).magnitude < minimaBase) continue;
                if (PisaOtro(sitio)) continue;

                // Buscamos terreno llano, con menos exigencia cuanto más cuesta encontrarlo
                float desnivel = Desnivel(sitio, out float media);
                if (desnivel > 3.5f + intento * 0.02f) continue;

                sitio.AlturaBase = media;
                return sitio;
            }
            return null;
        }

        // Mitad repartidos por igual, mitad más cerca de la base, que es donde más se juega
        Vector2 EnMapa(float limite, float minima)
        {
            if (azar.NextDouble() < 0.5) return EnAnillo(minima, limite);
            return centroMapa + new Vector2(Entre(-limite, limite), Entre(-limite, limite));
        }

        Vector2 EnAnillo(float desde, float hasta)
        {
            double angulo = azar.NextDouble() * Math.PI * 2.0;
            float distancia = Entre(desde, hasta);
            return centroBase + new Vector2((float)Math.Cos(angulo), (float)Math.Sin(angulo)) * distancia;
        }

        float Entre(float a, float b) => a + (b - a) * (float)azar.NextDouble();

        float Ajustar(float valor, float origen) => origen + (float)Math.Round((valor - origen) / celda) * celda;

        bool PisaOtro(Sitio nuevo)
        {
            foreach (Sitio otro in sitios)
            {
                float minima = otro.Radio + nuevo.Radio + ajustes.Separacion;
                if ((otro.Centro - nuevo.Centro).sqrMagnitude < minima * minima) return true;
            }
            return false;
        }

        // Diferencia entre lo más alto y lo más bajo de la zona, y la altura media
        float Desnivel(Sitio sitio, out float media)
        {
            float largo = sitio.EsSalto ? 60f : sitio.Radio * 0.6f;
            float ancho = sitio.EsSalto ? 14f : largo;
            float minimo = float.MaxValue, maximo = float.MinValue, suma = 0f;
            int muestras = 0;

            for (int i = -4; i <= 4; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    float u = i * 0.25f * largo, v = j * ancho;
                    float x = sitio.Centro.x + sitio.Direccion.x * u - sitio.Direccion.y * v;
                    float z = sitio.Centro.y + sitio.Direccion.y * u + sitio.Direccion.x * v;
                    float h = altura(x, z);
                    minimo = Math.Min(minimo, h);
                    maximo = Math.Max(maximo, h);
                    suma += h;
                    muestras++;
                }
            }
            media = suma / muestras;
            return maximo - minimo;
        }
    }

    private static readonly Vector2[] Direcciones =
    {
        new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(0f, -1f)
    };
}
