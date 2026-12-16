using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Resumen al terminar una salida. Mismo estilo que el HUD y la tienda (UiMinima)
public class PantallaFinSalida : MonoBehaviour
{
    [Header("Referencias (si se deja vacío, se busca solo)")]
    [SerializeField] private SalidaManager _manager;        // el objeto Salida

    [Header("Aspecto")]
    [SerializeField] private float _velocidadFundido = 2.5f;    // alfa por segundo (2.5 = 0.4 s)
    [SerializeField] private Color _colorFondo = new Color(0f, 0f, 0f, 1f);
    [SerializeField] private int _tamanoTitulo = 64;
    [SerializeField] private int _tamanoTexto = 30;

    private CanvasGroup _grupo;
    private Text _titulo;
    private Text _subtitulo;
    private Text _lista;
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
        _manager.NuevaSalida += Ocultar;
    }

    private void OnDisable()
    {
        if (!_listo) return;
        _manager.SalidaTerminada -= Mostrar;
        _manager.NuevaSalida -= Ocultar;
    }

    private void Update()
    {
        _grupo.alpha = Mathf.MoveTowards(_grupo.alpha, _alfaObjetivo, _velocidadFundido * Time.unscaledDeltaTime);
    }

    private void Mostrar(ResumenSalida resumen)
    {
        if (resumen.Motivo == MotivoFin.SinGasolina)
        {
            _titulo.text = "sin gasolina";
            _subtitulo.text = resumen.PiezasPerdidas > 0
                ? $"te remolcan a la base y pierdes el {Mathf.RoundToInt(resumen.FraccionPerdida * 100f)} % del botín ({resumen.PiezasPerdidas} piezas)"
                : "te remolcan a la base. no llevabas botín que perder";
        }
        else
        {
            _titulo.text = "de vuelta en la base";
            _subtitulo.text = "entregado en la tienda";
        }

        _lista.text = ConstruirLista(resumen.Entregado);
        _alfaObjetivo = 1f;
    }

    private void Ocultar()
    {
        _alfaObjetivo = 0f;
    }

    // "+metal x6", igual que los avisos junto al coche
    private string ConstruirLista(List<KeyValuePair<MaterialChatarra, int>> entregado)
    {
        if (entregado == null || entregado.Count == 0) return "nada";

        StringBuilder texto = new StringBuilder();
        foreach (KeyValuePair<MaterialChatarra, int> par in entregado)
        {
            texto.Append('+').Append(par.Key.Nombre.ToLower());
            if (par.Value > 1) texto.Append(" x").Append(par.Value);
            texto.Append('\n');
        }
        return texto.ToString();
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
        _titulo = UiMinima.CrearTexto("Titulo", fondo.transform, "", _tamanoTitulo, TextAnchor.MiddleCenter, UiMinima.Claro, UiMinima.Gruesa);
        UiMinima.Fijar(_titulo, centro, new Vector2(0f, 150f), new Vector2(1600f, 100f));

        _subtitulo = UiMinima.CrearTexto("Subtitulo", fondo.transform, "", _tamanoTexto - 4, TextAnchor.MiddleCenter, UiMinima.Tenue, UiMinima.Fina);
        UiMinima.Fijar(_subtitulo, centro, new Vector2(0f, 82f), new Vector2(1600f, 50f));

        _lista = UiMinima.CrearTexto("Lista", fondo.transform, "", _tamanoTexto, TextAnchor.UpperCenter, UiMinima.Claro, UiMinima.Gruesa);
        _lista.lineSpacing = 1.1f;
        UiMinima.Fijar(_lista, centro, new Vector2(0f, -180f), new Vector2(800f, 400f));
    }
}
