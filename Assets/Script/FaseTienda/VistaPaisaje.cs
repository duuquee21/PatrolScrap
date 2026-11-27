using UnityEngine;

// Va en una cámara extra. Dibuja el mundo en una textura que la tienda enseña como paisaje
[RequireComponent(typeof(Camera))]
public class VistaPaisaje : MonoBehaviour
{
    [Header("Resolución de la imagen (misma proporción que el hueco: 1190 x 390)")]
    [SerializeField] private int _ancho = 1536;
    [SerializeField] private int _alto = 504;
    [SerializeField] private int _suavizado = 2;   // antialiasing: 1, 2, 4 u 8

    private Camera _camara;
    private RenderTexture _textura;

    // Si alguien la pide antes de que se haya ejecutado Awake, se prepara en ese momento
    public RenderTexture Textura
    {
        get
        {
            Preparar();
            return _textura;
        }
    }

    private void Awake()
    {
        Preparar();
    }

    private void Preparar()
    {
        if (_textura != null) return;

        _camara = GetComponent<Camera>();

        int suavizado = Mathf.Clamp(Mathf.ClosestPowerOfTwo(_suavizado), 1, 8);
        _textura = new RenderTexture(_ancho, _alto, 24) { antiAliasing = suavizado, name = "VistaPaisaje" };

        _camara.targetTexture = _textura;   // la cámara dibuja en la textura, no en la pantalla
        _camara.enabled = false;            // apagada hasta que se abra la tienda
    }

    // La tienda la enciende al abrirse y la apaga al cerrarse
    public void Mostrar(bool activa)
    {
        Preparar();
        _camara.enabled = activa;
    }

    private void OnDestroy()
    {
        if (_textura == null) return;

        if (_camara != null) _camara.targetTexture = null;
        _textura.Release();
        Destroy(_textura);
    }
}