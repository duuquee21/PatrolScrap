using System.Collections.Generic;
using UnityEngine;

// Corta una malla cerrada en trozos con planos al azar, tapando cada corte para que los trozos se vean macizos.
// Solo son cuentas: no crea objetos. Lo usa CactusRompible
public static class CortadorMalla
{
    public struct Vertice
    {
        public Vector3 Pos;
        public Vector3 Normal;
        public Vector2 Uv;
    }

    // Triángulos sueltos: cada tres vértices, uno
    public class Trozo
    {
        public readonly List<Vertice> Piel = new List<Vertice>();       // la superficie original
        public readonly List<Vertice> Interior = new List<Vertice>();   // las tapas de los cortes

        public bool Vacio => Piel.Count == 0 && Interior.Count == 0;

        public Bounds Limites()
        {
            List<Vertice> primera = Piel.Count > 0 ? Piel : Interior;
            Bounds b = new Bounds(primera[0].Pos, Vector3.zero);
            foreach (Vertice v in Piel) b.Encapsulate(v.Pos);
            foreach (Vertice v in Interior) b.Encapsulate(v.Pos);
            return b;
        }
    }

    // Va partiendo siempre el trozo más largo, más o menos por la mitad y con el corte algo torcido
    public static List<Trozo> Cortar(Trozo entero, int cantidad, System.Random azar)
    {
        List<Trozo> trozos = new List<Trozo> { entero };
        float tamanoTotal = Mayor(entero.Limites().size);

        for (int intento = 0; intento < cantidad * 4 && trozos.Count < cantidad; intento++)
        {
            int elegido = 0;
            float mayor = -1f;
            for (int i = 0; i < trozos.Count; i++)
            {
                float largo = Mayor(trozos[i].Limites().size);
                if (largo > mayor) { mayor = largo; elegido = i; }
            }

            Trozo trozo = trozos[elegido];
            Bounds limites = trozo.Limites();
            Vector3 eje = EjeMayor(limites.size);
            Vector3 normal = (eje + new Vector3(Azar(azar), Azar(azar), Azar(azar)) * 0.4f).normalized;
            Vector3 punto = limites.center + eje * (mayor * 0.12f * Azar(azar));

            Partir(trozo, normal, punto, out Trozo a, out Trozo b);
            if (a.Vacio || b.Vacio) continue;

            trozos.RemoveAt(elegido);
            // Un corte puede soltar varias partes a la vez (por ejemplo, la punta del tronco y la de un brazo)
            foreach (Trozo parte in Separar(a)) trozos.Add(parte);
            foreach (Trozo parte in Separar(b)) trozos.Add(parte);
        }

        // Las astillas diminutas no se verían: fuera
        trozos.RemoveAll(t => Mayor(t.Limites().size) < tamanoTotal * 0.05f);
        return trozos;
    }

    private static float Azar(System.Random azar)
    {
        return (float)azar.NextDouble() * 2f - 1f;
    }

    private static float Mayor(Vector3 v)
    {
        return Mathf.Max(v.x, Mathf.Max(v.y, v.z));
    }

    private static Vector3 EjeMayor(Vector3 v)
    {
        if (v.y >= v.x && v.y >= v.z) return Vector3.up;
        return v.x >= v.z ? Vector3.right : Vector3.forward;
    }

    // ---------- Un corte ----------

    // "delante" es el lado hacia el que apunta la normal
    public static void Partir(Trozo trozo, Vector3 normal, Vector3 punto, out Trozo delante, out Trozo detras)
    {
        delante = new Trozo();
        detras = new Trozo();
        List<Vector3> bordes = new List<Vector3>();   // de dos en dos, en el sentido en que los recorre "delante"

        float d = Vector3.Dot(normal, punto);
        PartirLista(trozo.Piel, normal, d, delante.Piel, detras.Piel, bordes);
        PartirLista(trozo.Interior, normal, d, delante.Interior, detras.Interior, bordes);
        Tapar(bordes, normal, delante.Interior, detras.Interior);
    }

    private static void PartirLista(List<Vertice> origen, Vector3 normal, float d, List<Vertice> delante, List<Vertice> detras, List<Vector3> bordes)
    {
        for (int i = 0; i < origen.Count; i += 3)
        {
            Vertice a = origen[i], b = origen[i + 1], c = origen[i + 2];
            float da = Vector3.Dot(normal, a.Pos) - d;
            float db = Vector3.Dot(normal, b.Pos) - d;
            float dc = Vector3.Dot(normal, c.Pos) - d;
            bool la = da >= 0f, lb = db >= 0f, lc = dc >= 0f;

            if (la == lb && lb == lc)
            {
                Anadir(la ? delante : detras, a, b, c);
                continue;
            }

            // Giramos el triángulo para que "a" sea el vértice que se queda solo en su lado
            if (la == lc) { Vertice t = a; a = b; b = c; c = t; float dt = da; da = db; db = dc; dc = dt; la = lb; }
            else if (la == lb) { Vertice t = c; c = b; b = a; a = t; float dt = dc; dc = db; db = da; da = dt; la = lc; }

            Vertice ab = Cruce(a, da, b, db);
            Vertice ac = Cruce(a, da, c, dc);

            Anadir(la ? delante : detras, a, ab, ac);
            Anadir(la ? detras : delante, ab, b, c);
            Anadir(la ? detras : delante, ab, c, ac);

            if (ab.Pos.Equals(ac.Pos)) continue;   // el corte pasa justo por el vértice
            bordes.Add(la ? ab.Pos : ac.Pos);
            bordes.Add(la ? ac.Pos : ab.Pos);
        }
    }

    // Siempre se calcula del lado de delante al de detrás: así dos triángulos vecinos obtienen exactamente el mismo punto
    private static Vertice Cruce(Vertice a, float da, Vertice b, float db)
    {
        if (da < db)
        {
            Vertice v = a; a = b; b = v;
            float f = da; da = db; db = f;
        }

        float t = da / (da - db);
        return new Vertice
        {
            Pos = a.Pos + (b.Pos - a.Pos) * t,
            Normal = (a.Normal + (b.Normal - a.Normal) * t).normalized,
            Uv = a.Uv + (b.Uv - a.Uv) * t
        };
    }

    // Cada contorno del corte se cierra con un abanico desde su centro
    private static void Tapar(List<Vector3> bordes, Vector3 normal, List<Vertice> delante, List<Vertice> detras)
    {
        Grupos grupos = new Grupos();
        for (int i = 0; i < bordes.Count; i += 2) grupos.Unir(bordes[i], bordes[i + 1]);

        Dictionary<Vector3, Vector3> sumas = new Dictionary<Vector3, Vector3>();
        Dictionary<Vector3, int> cuentas = new Dictionary<Vector3, int>();
        for (int i = 0; i < bordes.Count; i += 2)
        {
            Vector3 raiz = grupos.Raiz(bordes[i]);
            sumas.TryGetValue(raiz, out Vector3 suma);
            cuentas.TryGetValue(raiz, out int cuenta);
            sumas[raiz] = suma + bordes[i];
            cuentas[raiz] = cuenta + 1;
        }

        for (int i = 0; i < bordes.Count; i += 2)
        {
            Vector3 raiz = grupos.Raiz(bordes[i]);
            Vector3 centro = sumas[raiz] / cuentas[raiz];

            // La tapa recorre el borde al revés que la piel: así mira hacia fuera en los dos lados
            Anadir(delante, De(bordes[i + 1], -normal), De(bordes[i], -normal), De(centro, -normal));
            Anadir(detras, De(bordes[i], normal), De(bordes[i + 1], normal), De(centro, normal));
        }
    }

    private static Vertice De(Vector3 posicion, Vector3 normal)
    {
        return new Vertice { Pos = posicion, Normal = normal };
    }

    private static void Anadir(List<Vertice> lista, Vertice a, Vertice b, Vertice c)
    {
        lista.Add(a);
        lista.Add(b);
        lista.Add(c);
    }

    // ---------- Partes sueltas ----------

    private static List<Trozo> Separar(Trozo trozo)
    {
        Grupos grupos = new Grupos();
        UnirTriangulos(trozo.Piel, grupos);
        UnirTriangulos(trozo.Interior, grupos);

        Dictionary<Vector3, Trozo> partes = new Dictionary<Vector3, Trozo>();
        Repartir(trozo.Piel, grupos, partes, true);
        Repartir(trozo.Interior, grupos, partes, false);
        return new List<Trozo>(partes.Values);
    }

    private static void UnirTriangulos(List<Vertice> lista, Grupos grupos)
    {
        for (int i = 0; i < lista.Count; i += 3)
        {
            grupos.Unir(lista[i].Pos, lista[i + 1].Pos);
            grupos.Unir(lista[i].Pos, lista[i + 2].Pos);
        }
    }

    private static void Repartir(List<Vertice> lista, Grupos grupos, Dictionary<Vector3, Trozo> partes, bool piel)
    {
        for (int i = 0; i < lista.Count; i += 3)
        {
            Vector3 raiz = grupos.Raiz(lista[i].Pos);
            if (!partes.TryGetValue(raiz, out Trozo parte))
            {
                parte = new Trozo();
                partes[raiz] = parte;
            }
            Anadir(piel ? parte.Piel : parte.Interior, lista[i], lista[i + 1], lista[i + 2]);
        }
    }

    // Qué puntos están conectados entre sí (union-find)
    private class Grupos
    {
        private readonly Dictionary<Vector3, Vector3> _padre = new Dictionary<Vector3, Vector3>();

        public Vector3 Raiz(Vector3 p)
        {
            if (!_padre.TryGetValue(p, out Vector3 padre))
            {
                _padre[p] = p;
                return p;
            }

            while (!padre.Equals(p))
            {
                Vector3 abuelo = _padre[padre];
                _padre[p] = abuelo;   // acorta el camino para la próxima vez
                p = abuelo;
                padre = _padre[p];
            }
            return p;
        }

        public void Unir(Vector3 a, Vector3 b)
        {
            Vector3 ra = Raiz(a);
            Vector3 rb = Raiz(b);
            if (!ra.Equals(rb)) _padre[ra] = rb;
        }
    }
}
