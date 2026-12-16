using System.Collections.Generic;
using UnityEngine;

// Modelos hechos con bloques, para jugar mientras no están los de Blender (ver Docs/Modelos_Blender.md).
// Usan los mismos nombres de pieza, así que se animan igual.
// Las posiciones son en metros desde la raíz: X derecha, Y arriba, Z delante
public static class ModelosProvisionales
{
    private static readonly Color Piel = new Color(0.71f, 0.47f, 0.31f);
    private static readonly Color Tela = new Color(0.81f, 0.77f, 0.68f);
    private static readonly Color Cuero = new Color(0.50f, 0.37f, 0.28f);
    private static readonly Color Rojo = new Color(0.83f, 0.44f, 0.35f);
    private static readonly Color Goma = new Color(0.22f, 0.22f, 0.24f);
    private static readonly Color Pelo = new Color(0.78f, 0.60f, 0.38f);
    private static readonly Color PeloOscuro = new Color(0.48f, 0.34f, 0.20f);
    private static readonly Color Pluma = new Color(0.29f, 0.23f, 0.20f);
    private static readonly Color Hueso = new Color(0.94f, 0.92f, 0.87f);
    private static readonly Color Amarillo = new Color(0.93f, 0.83f, 0.38f);
    private static readonly Color Chapa = new Color(0.31f, 0.64f, 0.63f);
    private static readonly Color Metal = new Color(0.62f, 0.64f, 0.67f);
    private static readonly Color Cristal = new Color(0.35f, 0.41f, 0.44f);
    private static readonly Color Madera = new Color(0.60f, 0.47f, 0.33f);
    private static readonly Color Oro = new Color(0.97f, 0.80f, 0.35f);
    private static readonly Color RocaClara = new Color(0.79f, 0.56f, 0.37f);
    private static readonly Color RocaOscura = new Color(0.61f, 0.38f, 0.25f);

    private static readonly Dictionary<Color, Material> Materiales = new Dictionary<Color, Material>();
    private static Mesh _cubo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Materiales.Clear();
        _cubo = null;
    }

    // ---------- Personas y animales ----------

    public static GameObject Persona()
    {
        Transform raiz = Raiz("Persona");
        Transform cuerpo = Pieza("Cuerpo", raiz, new Vector3(0f, 0.85f, 0f));
        Bloque(cuerpo, new Vector3(0f, 1.12f, 0f), new Vector3(0.50f, 0.62f, 0.30f), Tela);
        Bloque(cuerpo, new Vector3(0f, 0.84f, 0f), new Vector3(0.54f, 0.14f, 0.34f), Cuero);
        Bloque(cuerpo, new Vector3(0f, 1.38f, 0.04f), new Vector3(0.36f, 0.12f, 0.34f), Rojo);

        Transform cabeza = Pieza("Cabeza", cuerpo, new Vector3(0f, 1.42f, 0f));
        Bloque(cabeza, new Vector3(0f, 1.58f, 0f), new Vector3(0.32f, 0.34f, 0.32f), Piel);
        Bloque(cabeza, new Vector3(0f, 1.57f, 0.18f), new Vector3(0.07f, 0.09f, 0.08f), Piel);

        Transform sombrero = Pieza("Gorro_Sombrero", cabeza, new Vector3(0f, 1.74f, 0f));
        Bloque(sombrero, new Vector3(0f, 1.74f, 0f), new Vector3(0.66f, 0.05f, 0.66f), Cuero);
        Bloque(sombrero, new Vector3(0f, 1.84f, 0f), new Vector3(0.32f, 0.18f, 0.32f), Cuero);
        Transform turbante = Pieza("Gorro_Turbante", cabeza, new Vector3(0f, 1.74f, 0f));
        Bloque(turbante, new Vector3(0f, 1.78f, 0f), new Vector3(0.42f, 0.20f, 0.42f), Tela);
        Bloque(turbante, new Vector3(0f, 1.55f, -0.20f), new Vector3(0.26f, 0.40f, 0.06f), Tela);
        Transform gorra = Pieza("Gorro_Gorra", cabeza, new Vector3(0f, 1.74f, 0f));
        Bloque(gorra, new Vector3(0f, 1.78f, 0f), new Vector3(0.35f, 0.13f, 0.35f), Rojo);
        Bloque(gorra, new Vector3(0f, 1.74f, 0.24f), new Vector3(0.30f, 0.04f, 0.20f), Rojo);

        foreach (int lado in Lados)
        {
            string s = Sufijo(lado);
            Transform brazo = Pieza("Brazo" + s, cuerpo, new Vector3(lado * 0.30f, 1.36f, 0f));
            Bloque(brazo, new Vector3(lado * 0.32f, 1.14f, 0f), new Vector3(0.14f, 0.48f, 0.16f), Tela);
            Bloque(brazo, new Vector3(lado * 0.32f, 0.84f, 0f), new Vector3(0.15f, 0.16f, 0.17f), Piel);

            Transform pierna = Pieza("Pierna" + s, raiz, new Vector3(lado * 0.13f, 0.82f, 0f));
            Bloque(pierna, new Vector3(lado * 0.13f, 0.52f, 0f), new Vector3(0.19f, 0.60f, 0.21f), Cuero);
            Bloque(pierna, new Vector3(lado * 0.13f, 0.12f, 0.04f), new Vector3(0.21f, 0.24f, 0.33f), Goma);
        }

        Transform mochila = Pieza("Mochila", cuerpo, new Vector3(0f, 1.15f, -0.2f));
        Bloque(mochila, new Vector3(0f, 1.15f, -0.26f), new Vector3(0.38f, 0.46f, 0.22f), Cuero);
        return raiz.gameObject;
    }

    public static GameObject Camello()
    {
        Transform raiz = Raiz("Camello");
        Transform cuerpo = Pieza("Cuerpo", raiz, new Vector3(0f, 1.40f, 0f));
        Bloque(cuerpo, new Vector3(0f, 1.40f, 0f), new Vector3(0.72f, 0.72f, 1.60f), Pelo);
        Bloque(cuerpo, new Vector3(0f, 1.86f, -0.05f), new Vector3(0.46f, 0.36f, 0.72f), Pelo);
        Bloque(cuerpo, new Vector3(0f, 2.06f, -0.05f), new Vector3(0.30f, 0.22f, 0.42f), PeloOscuro);

        Transform cuello = Pieza("Cuello", raiz, new Vector3(0f, 1.46f, 0.72f));
        Bloque(cuello, new Vector3(0f, 1.46f, 1.00f), new Vector3(0.30f, 0.34f, 0.60f), Pelo);
        Bloque(cuello, new Vector3(0f, 1.82f, 1.24f), new Vector3(0.26f, 0.78f, 0.28f), Pelo);
        Transform cabeza = Pieza("Cabeza", cuello, new Vector3(0f, 2.14f, 1.22f));
        Bloque(cabeza, new Vector3(0f, 2.18f, 1.40f), new Vector3(0.28f, 0.26f, 0.56f), Pelo);
        Bloque(cabeza, new Vector3(0f, 2.12f, 1.68f), new Vector3(0.24f, 0.18f, 0.14f), PeloOscuro);
        Bloque(cabeza, new Vector3(0f, 2.34f, 1.24f), new Vector3(0.36f, 0.10f, 0.08f), PeloOscuro);

        Transform cola = Pieza("Cola", raiz, new Vector3(0f, 1.60f, -0.80f));
        Bloque(cola, new Vector3(0f, 1.28f, -0.86f), new Vector3(0.10f, 0.62f, 0.10f), PeloOscuro);

        foreach (int lado in Lados)
        {
            foreach (int fila in Lados)
            {
                string s = (fila > 0 ? "_D" : "_T") + (lado > 0 ? "D" : "I");
                float x = lado * 0.24f, z = fila * 0.60f;
                Transform pata = Pieza("Pata" + s, raiz, new Vector3(x, 1.25f, z));
                Bloque(pata, new Vector3(x, 0.95f, z), new Vector3(0.22f, 0.66f, 0.26f), Pelo);
                Transform bajo = Pieza("Bajo" + s, pata, new Vector3(x, 0.66f, z));
                Bloque(bajo, new Vector3(x, 0.38f, z), new Vector3(0.15f, 0.60f, 0.16f), Pelo);
                Bloque(bajo, new Vector3(x, 0.07f, z + 0.03f), new Vector3(0.22f, 0.14f, 0.28f), PeloOscuro);
            }
        }

        Transform montura = Pieza("Montura", cuerpo, new Vector3(0f, 1.7f, 0f));
        Bloque(montura, new Vector3(0f, 1.62f, -0.05f), new Vector3(0.80f, 0.44f, 0.84f), Rojo);
        Bloque(montura, new Vector3(0.46f, 1.34f, -0.05f), new Vector3(0.22f, 0.40f, 0.50f), Tela);
        Bloque(montura, new Vector3(-0.46f, 1.34f, -0.05f), new Vector3(0.22f, 0.40f, 0.50f), Tela);
        return raiz.gameObject;
    }

    public static GameObject Buitre()
    {
        Transform raiz = Raiz("Buitre");
        Transform cuerpo = Pieza("Cuerpo", raiz, Vector3.zero);
        Bloque(cuerpo, Vector3.zero, new Vector3(0.26f, 0.24f, 0.66f), Pluma);
        Bloque(cuerpo, new Vector3(0f, 0.04f, 0.34f), new Vector3(0.24f, 0.20f, 0.12f), Hueso);
        Transform cabeza = Pieza("Cabeza", cuerpo, new Vector3(0f, 0.04f, 0.38f));
        Bloque(cabeza, new Vector3(0f, 0.05f, 0.50f), new Vector3(0.13f, 0.13f, 0.22f), Piel);
        Bloque(cabeza, new Vector3(0f, 0.03f, 0.65f), new Vector3(0.06f, 0.07f, 0.12f), Amarillo);

        foreach (int lado in Lados)
        {
            string s = Sufijo(lado);
            Transform ala = Pieza("Ala" + s, raiz, new Vector3(lado * 0.10f, 0.06f, 0.05f));
            Bloque(ala, new Vector3(lado * 0.42f, 0.06f, 0.05f), new Vector3(0.66f, 0.05f, 0.50f), Pluma);
            Transform punta = Pieza("PuntaAla" + s, ala, new Vector3(lado * 0.74f, 0.06f, 0.05f));
            for (int i = 0; i < 4; i++)
                Bloque(punta, new Vector3(lado * 1.00f, 0.06f, 0.24f - i * 0.13f), new Vector3(0.58f - i * 0.06f, 0.04f, 0.09f), Pluma);
        }

        Transform cola = Pieza("Cola", raiz, new Vector3(0f, 0f, -0.30f));
        Bloque(cola, new Vector3(0f, 0f, -0.46f), new Vector3(0.36f, 0.04f, 0.34f), Pluma);
        Transform patas = Pieza("Patas", raiz, new Vector3(0f, -0.1f, -0.05f));
        Bloque(patas, new Vector3(0.07f, -0.22f, -0.05f), new Vector3(0.05f, 0.26f, 0.05f), Amarillo);
        Bloque(patas, new Vector3(-0.07f, -0.22f, -0.05f), new Vector3(0.05f, 0.26f, 0.05f), Amarillo);
        return raiz.gameObject;
    }

    // ---------- Objetos ----------

    public static GameObject CocheAveriado()
    {
        Transform raiz = Raiz("CocheAveriado");
        Transform carroceria = Pieza("Carroceria", raiz, new Vector3(0f, 0.6f, 0f));
        Bloque(carroceria, new Vector3(0f, 0.55f, -0.50f), new Vector3(1.56f, 0.50f, 2.36f), Chapa);
        Bloque(carroceria, new Vector3(0f, 0.42f, 1.10f), new Vector3(1.56f, 0.26f, 1.10f), Chapa);
        Bloque(carroceria, new Vector3(0f, 0.66f, 1.00f), new Vector3(0.80f, 0.26f, 0.70f), Metal);
        Bloque(carroceria, new Vector3(0f, 1.02f, -0.40f), new Vector3(1.38f, 0.48f, 1.50f), Cristal);
        Bloque(carroceria, new Vector3(0f, 1.30f, -0.40f), new Vector3(1.44f, 0.12f, 1.60f), Hueso);
        Bloque(carroceria, new Vector3(0f, 0.36f, 1.68f), new Vector3(1.66f, 0.16f, 0.14f), Metal);
        Bloque(carroceria, new Vector3(0f, 0.36f, -1.68f), new Vector3(1.66f, 0.16f, 0.14f), Metal);
        Bloque(carroceria, new Vector3(0.58f, 0.56f, 1.66f), new Vector3(0.24f, 0.20f, 0.06f), Amarillo);
        Bloque(carroceria, new Vector3(-0.58f, 0.56f, 1.66f), new Vector3(0.24f, 0.20f, 0.06f), Amarillo);

        Transform capo = Pieza("Capo", raiz, new Vector3(0f, 0.82f, 0.62f));
        Bloque(capo, new Vector3(0f, 0.83f, 1.13f), new Vector3(1.52f, 0.07f, 1.02f), Chapa);

        foreach (int lado in Lados)
        {
            foreach (int fila in Lados)
            {
                string s = (fila > 0 ? "_D" : "_T") + (lado > 0 ? "D" : "I");
                Vector3 eje = new Vector3(lado * 0.76f, 0.32f, fila * 1.08f);
                Transform rueda = Pieza("Rueda" + s, raiz, eje);
                Bloque(rueda, eje, new Vector3(0.22f, 0.60f, 0.60f), Goma);
                Bloque(rueda, eje, new Vector3(0.21f, 0.60f, 0.60f), Goma, Quaternion.Euler(45f, 0f, 0f));
                Bloque(rueda, eje + new Vector3(lado * 0.10f, 0f, 0f), new Vector3(0.08f, 0.26f, 0.26f), Metal);
            }
        }

        Pieza("Gancho", raiz, new Vector3(0f, 0.36f, 1.76f));
        return raiz.gameObject;
    }

    public static GameObject Cofre()
    {
        Transform raiz = Raiz("Cofre");
        Transform fondo = Pieza("Base", raiz, Vector3.zero);
        Bloque(fondo, new Vector3(0f, 0.28f, 0f), new Vector3(1.40f, 0.56f, 0.90f), Madera);
        Bloque(fondo, new Vector3(0.50f, 0.28f, 0f), new Vector3(0.12f, 0.60f, 0.94f), Metal);
        Bloque(fondo, new Vector3(-0.50f, 0.28f, 0f), new Vector3(0.12f, 0.60f, 0.94f), Metal);
        Transform oro = Pieza("Oro", raiz, new Vector3(0f, 0.56f, 0f));
        Bloque(oro, new Vector3(0f, 0.58f, 0f), new Vector3(1.20f, 0.16f, 0.72f), Oro);
        Transform tapa = Pieza("Tapa", raiz, new Vector3(0f, 0.58f, -0.45f));
        Bloque(tapa, new Vector3(0f, 0.78f, 0f), new Vector3(1.40f, 0.36f, 0.90f), Madera);
        Bloque(tapa, new Vector3(0.50f, 0.78f, 0f), new Vector3(0.12f, 0.40f, 0.94f), Metal);
        Bloque(tapa, new Vector3(-0.50f, 0.78f, 0f), new Vector3(0.12f, 0.40f, 0.94f), Metal);
        Bloque(tapa, new Vector3(0f, 0.62f, 0.48f), new Vector3(0.22f, 0.24f, 0.06f), Oro);
        Transform marca = Pieza("MarcaX", raiz, Vector3.zero);
        Bloque(marca, new Vector3(0f, 0.06f, 0f), new Vector3(0.45f, 0.12f, 3.6f), Rojo, Quaternion.Euler(0f, 45f, 0f));
        Bloque(marca, new Vector3(0f, 0.07f, 0f), new Vector3(0.45f, 0.12f, 3.6f), Rojo, Quaternion.Euler(0f, -45f, 0f));
        return raiz.gameObject;
    }

    // Poste con banderín, para ver de lejos dónde hay un salto
    public static GameObject Banderin()
    {
        Transform raiz = Raiz("Banderin");
        Bloque(raiz, new Vector3(0f, 1.6f, 0f), new Vector3(0.14f, 4.2f, 0.14f), Madera);
        Bloque(raiz, new Vector3(0.55f, 3.3f, 0f), new Vector3(1.00f, 0.60f, 0.05f), Rojo);
        return raiz.gameObject;
    }

    public static GameObject MapaEnrollado()
    {
        Transform raiz = Raiz("Mapa");
        Bloque(raiz, Vector3.zero, new Vector3(1.10f, 0.30f, 0.30f), Hueso);
        Bloque(raiz, Vector3.zero, new Vector3(1.08f, 0.30f, 0.30f), Hueso, Quaternion.Euler(45f, 0f, 0f));
        Bloque(raiz, Vector3.zero, new Vector3(0.16f, 0.36f, 0.36f), Rojo);
        return raiz.gameObject;
    }

    // ---------- Hitos ----------

    // Sin modelo propio ni de Kenney: se reconoce por el nombre y, si no, un montón de rocas
    public static GameObject Hito(string nombre)
    {
        if (nombre.Contains("Esqueleto")) return Esqueleto();
        if (nombre.Contains("Avioneta")) return Avioneta();
        return Arco();
    }

    private static GameObject Esqueleto()
    {
        Transform raiz = Raiz("Hito_Esqueleto");
        for (int i = 0; i < 7; i++)
        {
            float z = 7f - i * 2.6f;
            float k = 1f - Mathf.Abs(i - 2) * 0.12f;
            Bloque(raiz, new Vector3(0f, 7.0f * k, z), new Vector3(0.9f, 0.8f, 2.2f), Hueso, null, true);
            foreach (int lado in Lados)
            {
                if (i == 5 && lado > 0) continue;   // una costilla rota
                Bloque(raiz, new Vector3(lado * 2.2f * k, 6.3f * k, z), new Vector3(4.2f * k, 0.55f, 0.6f), Hueso, Quaternion.Euler(0f, 0f, -lado * 22f), true);
                Bloque(raiz, new Vector3(lado * 4.4f * k, 2.4f * k, z), new Vector3(0.6f, 7.0f * k, 0.6f), Hueso, Quaternion.Euler(0f, 0f, -lado * 6f), true);
            }
        }
        Bloque(raiz, new Vector3(6.5f, 1.2f, 11f), new Vector3(3.0f, 2.8f, 4.0f), Hueso, Quaternion.Euler(0f, 30f, 8f), true);
        Bloque(raiz, new Vector3(7.8f, 0.6f, 13.2f), new Vector3(2.0f, 1.2f, 2.4f), Hueso, Quaternion.Euler(0f, 30f, 8f), true);
        for (int i = 0; i < 5; i++)
            Bloque(raiz, new Vector3(Mathf.Sin(i * 0.6f) * 1.2f, 3.4f - i * 0.9f, -11.5f - i * 1.5f), new Vector3(0.9f - i * 0.1f, 0.8f, 1.3f), Hueso, null, true);
        return raiz.gameObject;
    }

    private static GameObject Avioneta()
    {
        Transform raiz = Raiz("Hito_Avioneta");
        Quaternion picado = Quaternion.Euler(12f, 0f, 6f);
        Bloque(raiz, new Vector3(0f, 1.8f, 0f), new Vector3(2.4f, 2.4f, 11f), Metal, picado, true);
        Bloque(raiz, new Vector3(0f, 1.9f, 0.5f), new Vector3(2.46f, 0.5f, 10f), Rojo, picado);
        Bloque(raiz, new Vector3(0f, 1.0f, 5.2f), new Vector3(2.0f, 1.2f, 1.2f), Cristal, picado);
        Bloque(raiz, new Vector3(0f, 4.8f, -5.4f), new Vector3(0.3f, 3.2f, 1.8f), Rojo, picado, true);
        Bloque(raiz, new Vector3(0f, 3.8f, -5.4f), new Vector3(5.4f, 0.25f, 1.5f), Metal, picado, true);
        Bloque(raiz, new Vector3(4.4f, 1.6f, 1.2f), new Vector3(6.6f, 0.35f, 2.2f), Metal, Quaternion.Euler(12f, 0f, -8f), true);
        Bloque(raiz, new Vector3(-7.5f, 0.3f, -2f), new Vector3(6.0f, 0.35f, 2.2f), Metal, Quaternion.Euler(4f, 50f, 5f), true);
        Bloque(raiz, new Vector3(-5.0f, 0.5f, 4.5f), new Vector3(1.2f, 1.2f, 2.2f), Goma, Quaternion.Euler(0f, 30f, 0f), true);
        for (int i = 0; i < 3; i++)
            Bloque(raiz, new Vector3(3.5f + i * 1.5f, 0.45f, -3.5f - i * 1.2f), Vector3.one * 1.1f, Madera, Quaternion.Euler(0f, i * 35f, 0f), true);
        return raiz.gameObject;
    }

    private static GameObject Arco()
    {
        Transform raiz = Raiz("Hito_Arco");
        for (int i = 0; i < 6; i++)
        {
            Color color = i % 2 == 0 ? RocaClara : RocaOscura;
            float y = -0.4f + i * 1.7f;
            Bloque(raiz, new Vector3(-7.6f + i * 0.18f, y, 0f), new Vector3(5.6f - i * 0.35f, 1.75f, 6.6f - i * 0.4f), color, Quaternion.Euler(0f, i * 7f, 0f), true);
            Bloque(raiz, new Vector3(7.4f - i * 0.12f, y, 0f), new Vector3(3.8f - i * 0.15f, 1.75f, 5.0f - i * 0.3f), color, Quaternion.Euler(0f, -i * 9f, 0f), true);
        }
        Bloque(raiz, new Vector3(0f, 9.6f, 0f), new Vector3(17.5f, 1.8f, 4.0f), RocaClara, Quaternion.Euler(0f, 4f, 2f), true);
        Bloque(raiz, new Vector3(-1.5f, 11.0f, 0f), new Vector3(12f, 1.3f, 3.2f), RocaOscura, Quaternion.Euler(0f, -6f, 3f), true);
        return raiz.gameObject;
    }

    // ---------- Piezas ----------

    private static readonly int[] Lados = { -1, 1 };

    // En Unity, X positiva es la derecha de quien mira hacia delante
    private static string Sufijo(int lado) => lado > 0 ? "_D" : "_I";

    private static Transform Raiz(string nombre)
    {
        return new GameObject(nombre).transform;
    }

    // Pieza vacía con el origen en su articulación. Todo se monta en el origen del mundo y sin giros,
    // por eso las posiciones del mundo son las de la raíz
    private static Transform Pieza(string nombre, Transform padre, Vector3 articulacion)
    {
        Transform pieza = new GameObject(nombre).transform;
        pieza.SetParent(padre, false);
        pieza.position = articulacion;
        return pieza;
    }

    private static void Bloque(Transform pieza, Vector3 centro, Vector3 tamano, Color color, Quaternion? giro = null, bool solido = false)
    {
        if (_cubo == null)
        {
            GameObject muestra = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubo = muestra.GetComponent<MeshFilter>().sharedMesh;
            muestra.SetActive(false);
            Object.Destroy(muestra);
        }

        GameObject bloque = new GameObject("Bloque", typeof(MeshFilter), typeof(MeshRenderer));
        bloque.transform.SetParent(pieza, false);
        bloque.transform.SetPositionAndRotation(centro, giro ?? Quaternion.identity);
        bloque.transform.localScale = tamano;
        bloque.GetComponent<MeshFilter>().sharedMesh = _cubo;
        bloque.GetComponent<MeshRenderer>().sharedMaterial = MaterialDe(color);
        if (solido) bloque.AddComponent<BoxCollider>();
    }

    private static Material MaterialDe(Color color)
    {
        if (Materiales.TryGetValue(color, out Material material)) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color, enableInstancing = true };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0f);
        Materiales[color] = material;
        return material;
    }
}
