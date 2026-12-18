using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Resumen al quedarte sin gasolina (volver a la tienda ya no termina nada). Mismo estilo que el HUD (UiMinima),
// con iconos en vez de frases: el surtidor en rojo, lo perdido ([maletero] -4) y debajo lo que te queda en el
// maletero ([metal] x6), que podrás vender al llegar a la base con la grúa
public class PantallaFinSalida : MonoBehaviour
{
    [Header("Referencias (si se deja vacío, se busca solo)")]
    [SerializeField] private SalidaManager _manager;        // el objeto Salida

    [Header("Aspecto")]
    [SerializeField] private float _velocidadFundido = 2.5f;    // alfa por segundo (2.5 = 0.4 s)
    [SerializeField] private Color _colorFondo = new Color(0f, 0f, 0f, 1f);
    [SerializeField] private int _tamanoIcono = 110;    // alto del icono grande (surtidor o casa)
    [SerializeField] private int _tamanoTexto = 36;

    private CanvasGroup _grupo;
    private FilaIconos _titulo;
    private FilaIconos _subtitulo;
    private RectTransform _lista;
    private float _alfaObjetivo;
    private bool _listo;

    private void Awake()
    {
        if (_manager == null) _manager = FindFirstObjectByType<SalidaManager>();

        if (_manager == null)
        {
            Debug.LogError("PantallaFinSalida: falta el SalidaManager en la escena.", this);
            enabled = false;
            return;
        }

        ConstruirInterfaz();
        _grupo.alpha = 0f;
        _listo = true;
    }

    private void OnEnable()
    {
        if (!_listo) return;
        _manager.SalidaTerminada += Mostrar;
        _manager.Rescatado += Ocultar;
        _manager.NuevaSalida += Ocultar;
    }

    private void OnDisable()
    {
        if (!_listo) return;
        _manager.SalidaTerminada -= Mostrar;
        _manager.Rescatado -= Ocultar;
        _manager.NuevaSalida -= Ocultar;
    }

    private void Update()
    {
        _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, _alfaObjetivo, _velocidadFundido * Time.unscaledDeltaTime);
    }

    private void Mostrar(ResumenSalida resumen)
    {
        _titulo.Color = UiMinima.Rojo;
        _titulo.Poner(HudSprites.Surtidor);
        if (resumen.PiezasPerdidas > 0) _subtitulo.Poner(IconoMapa.Maletero, "-" + resumen.PiezasPerdidas);
        else _subtitulo.Vaciar();

        ConstruirLista(resumen.EnMaletero);
        _alfaObjetivo = 1f;
    }

    private void Ocultar()
    {
        _alfaObjetivo = 0f;
    }

    // [metal] x6, una fila por material; si no te queda nada, [maletero] 0
    private void ConstruirLista(List<KeyValuePair<MaterialChatarra, int>> entregado)
    {
        for (int i = _lista.childCount - 1; i >= 0; i--) Destroy(_lista.GetChild(i).gameObject);

        if (entregado == null || entregado.Count == 0)
        {
            FilaIconos nada = FilaIconos.Crear("Nada", _lista, _tamanoTexto, TextAnchor.MiddleCenter, UiMinima.Tenue);
            nada.Poner(IconoMapa.Maletero, "0");
            return;
        }

        foreach (KeyValuePair<MaterialChatarra, int> par in entregado)
        {
            FilaIconos fila = FilaIconos.Crear("Material", _lista, _tamanoTexto, TextAnchor.MiddleCenter, UiMinima.Claro);
            fila.Poner(UiMinima.Material(par.Key), "x" + par.Value);
        }
    }

    // ---------- Construcción ----------

    private void ConstruirInterfaz()
    {
        GameObject objetoCanvas = new GameObject("CanvasFinSalida", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        objetoCanvas.transform.SetParent(transform, false);

        Canvas canvas = objetoCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;   // por encima del resto del HUD

        CanvasScaler escalador = objetoCanvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        _grupo = objetoCanvas.GetComponent<CanvasGroup>();
        _grupo.interactable = false;
        _grupo.blocksRaycasts = false;

        Image fondo = UiMinima.CrearImagen("Fondo", objetoCanvas.transform, _colorFondo);
        UiMinima.Estirar(fondo);

        Vector2 centro = new Vector2(0.5f, 0.5f);
        _titulo = FilaIconos.Crear("Titulo", fondo.transform, _tamanoIcono, TextAnchor.MiddleCenter, UiMinima.Claro);
        _titulo.Colocar(centro, new Vector2(0f, 170f));

        _subtitulo = FilaIconos.Crear("Perdido", fondo.transform, _tamanoTexto, TextAnchor.MiddleCenter, UiMinima.Rojo);
        _subtitulo.Colocar(centro, new Vector2(0f, 70f));

        // Columna de filas, de arriba abajo
        GameObject lista = new GameObject("Lista", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        lista.transform.SetParent(fondo.transform, false);
        _lista = (RectTransform)lista.transform;
        _lista.anchorMin = _lista.anchorMax = centro;
        _lista.pivot = new Vector2(0.5f, 1f);
        _lista.anchoredPosition = new Vector2(0f, 0f);
        VerticalLayoutGroup columna = lista.GetComponent<VerticalLayoutGroup>();
        columna.spacing = 12f;
        columna.childAlignment = TextAnchor.UpperCenter;
        columna.childControlWidth = columna.childControlHeight = true;
        columna.childForceExpandWidth = columna.childForceExpandHeight = false;
        ContentSizeFitter ajuste = lista.GetComponent<ContentSizeFitter>();
        ajuste.horizontalFit = ajuste.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }
}
