using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Estilo minimalista común a la tienda y al fin de salida, el mismo del HUD "Colina":
// letra Nunito en minúsculas, blanco cálido, sombra suave y nada de recuadros.
public static class UiMinima
{
    public const string Moneda = " $";

    public static readonly Color Claro = new Color(0.98f, 0.96f, 0.92f);
    public static readonly Color Tenue = new Color(0.98f, 0.96f, 0.92f, 0.72f);
    public static readonly Color Ambar = new Color(0.95f, 0.62f, 0.18f);
    public static readonly Color Verde = new Color(0.62f, 0.86f, 0.45f);
    public static readonly Color Rojo = new Color(0.96f, 0.40f, 0.30f);
    public static readonly Color Sombra = new Color(0f, 0f, 0f, 0.35f);

    private static Font _fina, _gruesa;
    private static Sprite _degradadoAbajo, _degradadoIzquierda;

    public static Font Fina { get { if (_fina == null) _fina = CargarFuente("Nunito-SemiBold"); return _fina; } }
    public static Font Gruesa { get { if (_gruesa == null) _gruesa = CargarFuente("Nunito-ExtraBold"); return _gruesa; } }

    // Degradados blancos (se tiñen con Image.color): opacos abajo, u opacos a la izquierda
    public static Sprite DegradadoAbajo { get { if (_degradadoAbajo == null) _degradadoAbajo = CrearDegradado(true); return _degradadoAbajo; } }
    public static Sprite DegradadoIzquierda { get { if (_degradadoIzquierda == null) _degradadoIzquierda = CrearDegradado(false); return _degradadoIzquierda; } }

    private static Font CargarFuente(string nombre)
    {
        Font fuente = Resources.Load<Font>("UI_Conduccion/Fuentes/" + nombre);
        return fuente != null ? fuente : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    public static Text CrearTexto(string nombre, Transform padre, string contenido, int tamano, TextAnchor alineacion, Color color, Font fuente)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Shadow));
        objeto.transform.SetParent(padre, false);

        Text texto = objeto.GetComponent<Text>();
        texto.font = fuente;
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.color = color;
        texto.text = contenido;
        texto.raycastTarget = false;
        texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        texto.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow sombra = objeto.GetComponent<Shadow>();
        sombra.effectColor = Sombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
        return texto;
    }

    public static Image CrearImagen(string nombre, Transform padre, Color color, Sprite sprite = null)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(padre, false);

        Image imagen = objeto.GetComponent<Image>();
        imagen.color = color;
        imagen.sprite = sprite;
        imagen.raycastTarget = false;
        return imagen;
    }

    // Botón de solo texto: ámbar con el ratón encima y apagado si no se puede usar
    public static Button CrearBoton(string nombre, Transform padre, string contenido, int tamano, TextAnchor alineacion, UnityAction accion)
    {
        // El color lo pone el botón, que multiplica: por eso el texto es blanco
        Text texto = CrearTexto(nombre, padre, contenido, tamano, alineacion, Color.white, Gruesa);
        texto.raycastTarget = true;

        Button boton = texto.gameObject.AddComponent<Button>();
        boton.targetGraphic = texto;
        boton.onClick.AddListener(accion);

        ColorBlock colores = boton.colors;
        colores.normalColor = Claro;
        colores.selectedColor = Claro;
        colores.highlightedColor = Ambar;
        colores.pressedColor = Ambar * 0.8f + new Color(0f, 0f, 0f, 0.2f);
        colores.disabledColor = new Color(Claro.r, Claro.g, Claro.b, 0.35f);
        boton.colors = colores;

        // Sin navegación no se queda "seleccionado" tras pulsarlo, y vuelve a responder al ratón
        Navigation navegacion = boton.navigation;
        navegacion.mode = Navigation.Mode.None;
        boton.navigation = navegacion;
        return boton;
    }

    // Botón hecho de iconos (ver FilaIconos): [A] 36 $. Crece un poco con el ratón encima; Activar lo apaga
    public static Button CrearBotonFila(string nombre, Transform padre, int tamano, TextAnchor alineacion, UnityAction accion, out FilaIconos fila)
    {
        fila = FilaIconos.Crear(nombre, padre, tamano, alineacion, Claro);
        Image zona = fila.gameObject.AddComponent<Image>();
        zona.color = Color.clear;   // invisible, pero recibe el ratón en toda la fila

        Button boton = fila.gameObject.AddComponent<Button>();
        boton.targetGraphic = zona;
        boton.transition = Selectable.Transition.None;
        boton.onClick.AddListener(accion);

        Navigation navegacion = boton.navigation;
        navegacion.mode = Navigation.Mode.None;
        boton.navigation = navegacion;
        return boton;
    }

    // Enciende o apaga un botón de iconos: apagado, se ve tenue y no responde
    public static void Activar(Button boton, bool activo)
    {
        boton.interactable = activo;
        FilaIconos fila = boton.GetComponent<FilaIconos>();
        if (fila == null) return;
        fila.Alfa = activo ? 1f : 0.35f;
        if (!activo) fila.transform.localScale = Vector3.one;
    }

    // Un material en una fila de iconos: su icono, o un disco de su color si no tiene
    public static object Material(MaterialChatarra material)
    {
        return (material.Icono, material.Icono != null ? Color.white : material.Color);
    }

    // La zona que recibe el ratón se ajusta a lo que ocupa el texto
    public static void AjustarAlTexto(Component elemento)
    {
        ContentSizeFitter ajuste = elemento.gameObject.AddComponent<ContentSizeFitter>();
        ajuste.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        ajuste.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    public static void Subrayar(Component elemento)
    {
        Image linea = CrearImagen("Subrayado", elemento.transform, Ambar);
        RectTransform r = linea.rectTransform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(1f, 0f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(0f, 3f);
    }

    // Ancla y pivote en el mismo punto: la posición se mide desde esa esquina de la pantalla
    public static void Fijar(Component elemento, Vector2 ancla, Vector2 posicion, Vector2 tamano)
    {
        RectTransform rect = (RectTransform)elemento.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = ancla;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamano;
    }

    public static void Estirar(Component elemento)
    {
        RectTransform rect = (RectTransform)elemento.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Sprite CrearDegradado(bool vertical)
    {
        const int n = 128;
        int ancho = vertical ? 1 : n;
        int alto = vertical ? n : 1;

        Texture2D textura = new Texture2D(ancho, alto, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixeles = new Color32[n];
        for (int i = 0; i < n; i++)
        {
            float t = 1f - i / (float)(n - 1);
            pixeles[i] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, t) * 255f));
        }

        textura.SetPixels32(pixeles);
        textura.Apply();
        return Sprite.Create(textura, new Rect(0, 0, ancho, alto), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }
}
