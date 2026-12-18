using System;
using System.Collections.Generic;
using UnityEngine;

public enum IconoMapa { Base, Hito, Salto, Persona, Coche, Camello, Tornado, Cofre, Mapa, Ok, Maletero }

// Algo que se ve en la brújula
public class MarcaMapa
{
    public IconoMapa Icono;
    public Transform Objeto;       // si se mueve; si no, se usa Posicion
    public Vector3 Posicion;
    public float Alcance;          // m a los que empieza a verse. 0 = siempre
    public Color Color = UiMinima.Claro;
    public bool Visible = true;

    public Vector3 Punto => Objeto != null ? Objeto.position : Posicion;
}

// Lista común: cada sistema apunta aquí lo suyo y HudConduccion lo dibuja
public static class MarcasMapa
{
    private const int Lado = 64;

    private static readonly List<MarcaMapa> Lista = new List<MarcaMapa>();
    private static readonly Dictionary<IconoMapa, Sprite> Sprites = new Dictionary<IconoMapa, Sprite>();

    public static IReadOnlyList<MarcaMapa> Todas => Lista;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Lista.Clear();
        Sprites.Clear();
    }

    public static MarcaMapa Nueva(IconoMapa icono, Transform objeto, Vector3 posicion, float alcance, Color color)
    {
        MarcaMapa marca = new MarcaMapa { Icono = icono, Objeto = objeto, Posicion = posicion, Alcance = alcance, Color = color };
        Lista.Add(marca);
        return marca;
    }

    public static void Quitar(MarcaMapa marca)
    {
        Lista.Remove(marca);
    }

    // Siluetas blancas, que se tiñen con Image.color
    public static Sprite SpriteDe(IconoMapa icono)
    {
        if (Sprites.TryGetValue(icono, out Sprite sprite) && sprite != null) return sprite;

        Color32[] pixeles = Dibujar(icono);
        Texture2D textura = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        textura.SetPixels32(pixeles);
        textura.Apply();

        sprite = Sprite.Create(textura, new Rect(0, 0, Lado, Lado), new Vector2(0.5f, 0.5f), 100f);
        Sprites[icono] = sprite;
        return sprite;
    }

    // Cada píxel se mira en 16 puntos: así los bordes salen suaves
    public static Color32[] Dibujar(IconoMapa icono)
    {
        const int muestras = 4;
        Color32[] pixeles = new Color32[Lado * Lado];

        for (int y = 0; y < Lado; y++)
        {
            for (int x = 0; x < Lado; x++)
            {
                int dentro = 0;
                for (int i = 0; i < muestras * muestras; i++)
                {
                    float px = x + (i % muestras + 0.5f) / muestras;
                    float py = y + (i / muestras + 0.5f) / muestras;
                    if (Dentro(icono, px, py)) dentro++;
                }
                pixeles[y * Lado + x] = new Color32(255, 255, 255, (byte)(dentro * 255 / (muestras * muestras)));
            }
        }
        return pixeles;
    }

    // Coordenadas de 0 a 64, con la Y hacia arriba
    private static bool Dentro(IconoMapa icono, float x, float y)
    {
        float cx = Math.Abs(x - 32f);   // distancia al eje central, para lo simétrico
        switch (icono)
        {
            case IconoMapa.Base:
                bool tejado = y >= 32f && y <= 58f && cx <= (58f - y) * 1.08f;
                bool pared = y >= 8f && y < 34f && cx <= 19f;
                bool puerta = y < 24f && cx <= 5.5f;
                return tejado || (pared && !puerta);

            case IconoMapa.Hito:   // chincheta de mapa
                bool cabeza = Circulo(x, y, 32f, 40f, 18f);
                bool punta = y >= 6f && y <= 34f && cx <= (y - 6f) * 0.60f;
                return (cabeza || punta) && !Circulo(x, y, 32f, 40f, 7f);

            case IconoMapa.Salto:   // rampa y algo volando
                bool rampa = x >= 6f && x <= 44f && y >= 12f && y <= 12f + (x - 6f) * 0.62f;
                return rampa || Circulo(x, y, 50f, 49f, 7.5f);

            case IconoMapa.Persona:
                return Circulo(x, y, 32f, 47f, 11f) || (y >= 8f && y <= 33f && Elipse(x, y, 32f, 8f, 20f, 25f));

            case IconoMapa.Coche:
                bool carroceria = Caja(x, y, 6f, 20f, 58f, 34f);
                bool cabina = y >= 34f && y <= 48f && x >= 16f + (y - 34f) * 0.35f && x <= 46f - (y - 34f) * 0.6f;
                bool ruedas = Circulo(x, y, 18f, 18f, 7.5f) || Circulo(x, y, 46f, 18f, 7.5f);
                return carroceria || cabina || ruedas;

            case IconoMapa.Camello:
                bool cuerpo = Elipse(x, y, 26f, 32f, 18f, 9f) || Elipse(x, y, 26f, 41f, 8f, 9f);
                bool patas = Caja(x, y, 11f, 8f, 16f, 32f) || Caja(x, y, 19f, 8f, 23f, 30f) || Caja(x, y, 29f, 8f, 33f, 30f) || Caja(x, y, 36f, 8f, 41f, 32f);
                bool cuello = Caja(x, y, 46f, 30f, 52f, 54f) || Caja(x, y, 38f, 28f, 52f, 35f) || Caja(x, y, 46f, 49f, 61f, 56f);
                return cuerpo || patas || cuello;

            case IconoMapa.Cofre:   // baúl con tapa curva y cerradura
                bool baul = Caja(x, y, 8f, 8f, 56f, 31f);
                bool tapa = y >= 34f && Elipse(x, y, 32f, 34f, 24f, 18f);
                bool cerradura = Caja(x, y, 28.5f, 20f, 35.5f, 30f);
                return (baul || tapa) && !cerradura;

            case IconoMapa.Mapa:   // mapa plegado en tres, con una X en el centro
                if (x < 6f || x > 58f) return false;
                int pliegue = Math.Min(2, (int)((x - 6f) / 17.33f));
                float enPliegue = (x - 6f - pliegue * 17.33f) / 17.33f;   // 0 a 1 dentro de cada parte
                float caida = (pliegue % 2 == 0 ? enPliegue : 1f - enPliegue) * 6f;
                bool hoja = y >= 10f + caida && y <= 52f + caida && enPliegue > 0.04f;
                float mx = x - 32f, my = y - 34f;
                bool cruz = Math.Abs(mx) < 7f && Math.Abs(my) < 7f && (Math.Abs(mx - my) < 2.6f || Math.Abs(mx + my) < 2.6f);
                return hoja && !cruz;

            case IconoMapa.Ok:   // visto bueno
                return Segmento(x, y, 10f, 34f, 26f, 17f) < 5.5f || Segmento(x, y, 26f, 17f, 55f, 48f) < 5.5f;

            case IconoMapa.Maletero:   // caja abierta, con la tapa levantada y algo dentro
                bool paredes = Caja(x, y, 8f, 8f, 56f, 36f) && !Caja(x, y, 15f, 15f, 49f, 37f);
                bool tapaAbierta = Segmento(x, y, 11.5f, 39f, 46f, 57f) < 3.5f;
                return paredes || tapaAbierta || Circulo(x, y, 29f, 27f, 8f) || Caja(x, y, 37f, 15f, 45f, 30f);

            default:   // Tornado: franjas cada vez más estrechas
                for (int i = 0; i < 5; i++)
                {
                    float medio = 25f - i * 5f;
                    float centro = 32f + (i % 2 == 0 ? 1f : -1f) * i * 1.1f;
                    if (Caja(x, y, centro - medio, 49f - i * 10f, centro + medio, 55f - i * 10f)) return true;
                }
                return false;
        }
    }

    private static bool Circulo(float x, float y, float cx, float cy, float r) => Elipse(x, y, cx, cy, r, r);

    // Distancia del punto al segmento
    private static float Segmento(float x, float y, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float t = Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
        float px = ax + dx * t - x, py = ay + dy * t - y;
        return (float)Math.Sqrt(px * px + py * py);
    }

    private static bool Elipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1f;
    }

    private static bool Caja(float x, float y, float x0, float y0, float x1, float y1)
    {
        return x >= x0 && x <= x1 && y >= y0 && y <= y1;
    }
}
