using System;
using System.Collections.Generic;

// La forma que cada sitio le da al terreno. La usa TerrenoArena al generar la malla.
// u = metros a lo largo del salto (en el sentido de la marcha), v = metros hacia los lados
public static class SaltoTerreno
{
    public const float MedioAncho = 8f;      // m: la rampa mide el doble
    public const float Caida = 9f;           // m que tarda en bajar por los lados

    // Salto de duna: una rampa y una bajada larga. Se pasa a cualquier velocidad
    public const float AltoDuna = 4.5f;
    private const float RampaDuna = 26f;
    private const float BajadaDuna = 34f;

    // Cañón: dos colinas iguales con un hueco en medio. Se puede saltar en los dos sentidos.
    // Con estas medidas, a velocidad normal casi siempre te caes y con turbo pasas siempre
    public const float AltoCanon = 4.5f;
    public const float HuecoCanon = 20f;     // múltiplo de 4, para que los bordes caigan en vértices del terreno
    private const float RampaCanon = 30f;
    private const float FondoCanon = -2f;

    private const float RadioHito = 18f;     // m llanos bajo un hito

    // Retoca las alturas del terreno (rejilla de (n+1) x (n+1) puntos que empieza en x0, z0)
    public static void Moldear(List<Sitio> sitios, float[] alturas, int n, float celda, float x0, float z0)
    {
        foreach (Sitio sitio in sitios)
        {
            float alcance = Alcance(sitio);
            if (alcance <= 0f) continue;

            int desdeX = Math.Max(0, (int)Math.Floor((sitio.Centro.x - alcance - x0) / celda));
            int hastaX = Math.Min(n, (int)Math.Ceiling((sitio.Centro.x + alcance - x0) / celda));
            int desdeZ = Math.Max(0, (int)Math.Floor((sitio.Centro.y - alcance - z0) / celda));
            int hastaZ = Math.Min(n, (int)Math.Ceiling((sitio.Centro.y + alcance - z0) / celda));

            for (int z = desdeZ; z <= hastaZ; z++)
            {
                for (int x = desdeX; x <= hastaX; x++)
                {
                    int i = z * (n + 1) + x;
                    alturas[i] = Aplicar(sitio, x0 + x * celda, z0 + z * celda, alturas[i]);
                }
            }
        }
    }

    // Hasta dónde hay que recalcular el terreno alrededor del sitio
    public static float Alcance(Sitio sitio)
    {
        switch (sitio.Tipo)
        {
            case TipoSitio.SaltoDuna:
            case TipoSitio.Canon: return 78f;
            case TipoSitio.Hito: return RadioHito + 16f;
            default: return 0f;
        }
    }

    // Altura final en un punto, partiendo de la que tendría el terreno sin el sitio
    public static float Aplicar(Sitio sitio, float x, float z, float natural)
    {
        float dx = x - sitio.Centro.x;
        float dz = z - sitio.Centro.y;

        if (sitio.Tipo == TipoSitio.Hito)
        {
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            return Mezclar(natural, sitio.AlturaBase, 1f - Suave(RadioHito, RadioHito + 16f, d));
        }
        if (!sitio.EsSalto) return natural;

        float u = dx * sitio.Direccion.x + dz * sitio.Direccion.y;
        float v = Math.Abs(dx * -sitio.Direccion.y + dz * sitio.Direccion.x);

        bool canon = sitio.Tipo == TipoSitio.Canon;
        float antes = canon ? HuecoCanon * 0.5f + RampaCanon : RampaDuna;
        float despues = canon ? antes : BajadaDuna;

        // Alrededor se funde con las dunas
        float peso = (1f - Suave(18f, 44f, v))
                   * Suave(-antes - 30f, -antes - 2f, u)
                   * (1f - Suave(despues + 2f, despues + 30f, u));
        if (peso <= 0f) return natural;

        return Mezclar(natural, sitio.AlturaBase + (canon ? PerfilCanon(u, v) : PerfilDuna(u, v)), peso);
    }

    private static float PerfilDuna(float u, float v)
    {
        float alto = u <= 0f ? Rampa(1f + u / RampaDuna, 1.6f) : 1f - Suave(0f, BajadaDuna, u);
        return AltoDuna * alto * Lados(v);
    }

    private static float PerfilCanon(float u, float v)
    {
        float distancia = Math.Abs(u) - HuecoCanon * 0.5f;   // m desde el borde, hacia fuera del hueco
        if (distancia > -0.01f) return AltoCanon * Rampa(1f - distancia / RampaCanon, 1.9f) * Lados(v);

        // El fondo sube hacia los lados: por ahí se sale
        return FondoCanon * (1f - Suave(MedioAncho, MedioAncho + 20f, v));
    }

    // 0 al empezar la rampa, 1 en el borde. Cuanto mayor la curva, más empinado el final
    private static float Rampa(float t, float curva)
    {
        return t <= 0f ? 0f : (float)Math.Pow(Math.Min(t, 1f), curva);
    }

    private static float Lados(float v)
    {
        return 1f - Suave(MedioAncho, MedioAncho + Caida, v);
    }

    private static float Mezclar(float a, float b, float t)
    {
        return a + (b - a) * t;
    }

    // De 0 a 1 entre dos valores, sin esquinas
    private static float Suave(float desde, float hasta, float valor)
    {
        float t = Math.Max(0f, Math.Min(1f, (valor - desde) / (hasta - desde)));
        return t * t * (3f - 2f * t);
    }
}
