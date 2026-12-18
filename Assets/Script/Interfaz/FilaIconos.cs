using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Una fila de iconos y textos cortos, en lugar de frases: [E] [coche], [rampa] 23 m +15 $...
// Partes que entiende Poner:
//   Accion           el icono de la tecla o botón (cambia solo si pasas del teclado al mando)
//   IconoMapa        un icono de los sitios (persona, coche, tornado...), del color de la fila
//   Sprite           cualquier otro icono, del color de la fila
//   (Sprite, Color)  un icono con su propio color (null = un disco de ese color, para los materiales)
//   string           un texto corto, del color de la fila
[RequireComponent(typeof(CanvasGroup))]
public class FilaIconos : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public int Tamano = 30;                  // alto de los iconos; la letra es algo menor
    public Font Letra;
    public bool Sombra = true;

    private readonly List<Image> _imagenes = new List<Image>();
    private readonly List<Text> _textos = new List<Text>();
    private readonly List<(Graphic grafico, bool propio)> _usados = new List<(Graphic, bool)>();
    private object[] _partes = new object[0];
    private Color _color = UiMinima.Claro;
    private bool _conControles;
    private CanvasGroup _grupo;

    public float Alfa
    {
        get => Grupo.alpha;
        set => Grupo.alpha = value;
    }

    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            foreach ((Graphic grafico, bool propio) in _usados)
            {
                if (!propio) grafico.color = value;
            }
        }
    }

    private CanvasGroup Grupo => _grupo != null ? _grupo : (_grupo = GetComponent<CanvasGroup>());

    // Crea la fila. alineacion dice hacia dónde crece: izquierda, centro o derecha
    public static FilaIconos Crear(string nombre, Transform padre, int tamano, TextAnchor alineacion, Color color, Font letra = null)
    {
        GameObject objeto = new GameObject(nombre, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        objeto.transform.SetParent(padre, false);

        HorizontalLayoutGroup grupo = objeto.GetComponent<HorizontalLayoutGroup>();
        grupo.spacing = Mathf.Round(tamano * 0.28f);
        grupo.childAlignment = alineacion;
        grupo.childControlWidth = grupo.childControlHeight = true;
        grupo.childForceExpandWidth = grupo.childForceExpandHeight = false;

        ContentSizeFitter ajuste = objeto.GetComponent<ContentSizeFitter>();
        ajuste.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        ajuste.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // El pivote en el lado hacia el que no crece
        RectTransform rect = (RectTransform)objeto.transform;
        float x = alineacion == TextAnchor.MiddleLeft || alineacion == TextAnchor.UpperLeft || alineacion == TextAnchor.LowerLeft ? 0f
                : alineacion == TextAnchor.MiddleRight || alineacion == TextAnchor.UpperRight || alineacion == TextAnchor.LowerRight ? 1f : 0.5f;
        rect.pivot = new Vector2(x, 0.5f);

        FilaIconos fila = objeto.AddComponent<FilaIconos>();
        fila.Tamano = tamano;
        fila.Letra = letra != null ? letra : UiMinima.Gruesa;
        fila._color = color;
        return fila;
    }

    // Ancla en ese punto de su padre, sin tocar el pivote (que dice hacia dónde crece)
    public void Colocar(Vector2 ancla, Vector2 posicion)
    {
        RectTransform rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = ancla;
        rect.anchoredPosition = posicion;
    }

    private void OnEnable()
    {
        Controles.Cambiado += AlCambiarControles;
    }

    private void OnDisable()
    {
        Controles.Cambiado -= AlCambiarControles;
    }

    // Si la fila es un botón (UiMinima.CrearBotonFila), crece un poco con el ratón encima
    public void OnPointerEnter(PointerEventData datos)
    {
        Button boton = GetComponent<Button>();
        if (boton != null && boton.interactable) transform.localScale = Vector3.one * 1.08f;
    }

    public void OnPointerExit(PointerEventData datos)
    {
        transform.localScale = Vector3.one;
    }

    private void AlCambiarControles()
    {
        if (_conControles) Redibujar();
    }

    public void Poner(params object[] partes)
    {
        _partes = partes ?? new object[0];
        Redibujar();
    }

    public void Vaciar() => Poner();

    private void Redibujar()
    {
        _usados.Clear();
        _conControles = false;
        int imagenes = 0, textos = 0, orden = 0;

        foreach (object parte in _partes)
        {
            switch (parte)
            {
                case null:
                    break;
                case Accion accion:
                    _conControles = true;
                    foreach (Sprite sprite in Controles.Iconos(accion))
                        PonerImagen(imagenes++, orden++, sprite, Color.white, true, 1.15f);   // las teclas van en su color
                    break;
                case IconoMapa icono:
                    PonerImagen(imagenes++, orden++, MarcasMapa.SpriteDe(icono), _color, false, 1f);
                    break;
                case Sprite sprite:
                    PonerImagen(imagenes++, orden++, sprite, _color, false, 1f);
                    break;
                case System.ValueTuple<Sprite, Color> conColor:
                    Sprite propio = conColor.Item1;
                    PonerImagen(imagenes++, orden++, propio != null ? propio : HudSprites.Disco, conColor.Item2, true, propio != null ? 1f : 0.6f);
                    break;
                case string texto:
                    if (texto.Length == 0) break;
                    PonerTexto(textos++, orden++, texto);
                    break;
                default:
                    PonerTexto(textos++, orden++, parte.ToString());
                    break;
            }
        }

        for (int i = imagenes; i < _imagenes.Count; i++) _imagenes[i].gameObject.SetActive(false);
        for (int i = textos; i < _textos.Count; i++) _textos[i].gameObject.SetActive(false);
    }

    private void PonerImagen(int i, int orden, Sprite sprite, Color color, bool propio, float escala)
    {
        if (i >= _imagenes.Count)
        {
            Image nueva = UiMinima.CrearImagen("Icono", transform, Color.white);
            nueva.preserveAspect = true;
            nueva.gameObject.AddComponent<LayoutElement>();
            if (Sombra) PonerSombra(nueva.gameObject);
            _imagenes.Add(nueva);
        }

        Image imagen = _imagenes[i];
        imagen.gameObject.SetActive(true);
        imagen.transform.SetSiblingIndex(orden);
        imagen.sprite = sprite;
        imagen.color = color;
        LayoutElement medida = imagen.GetComponent<LayoutElement>();
        medida.preferredWidth = medida.preferredHeight = Mathf.Round(Tamano * escala);
        _usados.Add((imagen, propio));
    }

    private void PonerTexto(int i, int orden, string contenido)
    {
        if (i >= _textos.Count)
        {
            Text nuevo = UiMinima.CrearTexto("Texto", transform, "", Mathf.RoundToInt(Tamano * 0.9f), TextAnchor.MiddleLeft, _color, Letra);
            if (!Sombra) nuevo.GetComponent<Shadow>().enabled = false;
            _textos.Add(nuevo);
        }

        Text texto = _textos[i];
        texto.gameObject.SetActive(true);
        texto.transform.SetSiblingIndex(orden);
        texto.font = Letra;
        texto.fontSize = Mathf.RoundToInt(Tamano * 0.9f);
        texto.text = contenido;
        texto.color = _color;
        _usados.Add((texto, false));
    }

    private static void PonerSombra(GameObject objeto)
    {
        Shadow sombra = objeto.AddComponent<Shadow>();
        sombra.effectColor = UiMinima.Sombra;
        sombra.effectDistance = new Vector2(1.5f, -2f);
    }
}
