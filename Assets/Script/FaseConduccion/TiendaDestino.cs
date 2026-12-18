using UnityEngine;

// El puesto de la tienda. Lo que le llega volando del maletero (DescargaBotin) se vende al momento,
// a su precio base, y se cobra en la Cartera. No guarda nada: no hay stock
public class TiendaDestino : MonoBehaviour
{
    [Header("Punto de llegada")]
    [SerializeField] private float _alturaEntrada = 2f;    // m sobre el centro del cubo: por dónde "entran" las piezas

    [Header("Pulso al recibir")]
    [SerializeField] private float _fuerzaPulso = 0.12f;   // 0.12 = el cubo crece un 12 %
    [SerializeField] private float _velocidadPulso = 5f;

    private Cartera _cartera;
    private Vector3 _escalaBase;
    private float _pulso;   // 1 = recién recibido, 0 = en reposo

    // material, unidades y dinero cobrado, con cada pieza que llega
    public event System.Action<MaterialChatarra, int, int> Vendido;

    public Vector3 PuntoEntrada => transform.position + Vector3.up * _alturaEntrada;

    private void Awake()
    {
        _escalaBase = transform.localScale;
        _cartera = FindFirstObjectByType<Cartera>();
        if (_cartera == null) Debug.LogWarning("TiendaDestino: no hay Cartera en la escena; lo vendido no se cobrará.", this);
    }

    private void Update()
    {
        if (_pulso <= 0f) return;

        _pulso = Mathf.MoveTowards(_pulso, 0f, _velocidadPulso * Time.deltaTime);
        transform.localScale = _escalaBase * (1f + _fuerzaPulso * _pulso);
    }

    // Vende esas unidades a su precio base
    public void Recibir(MaterialChatarra tipo, int cantidad)
    {
        if (cantidad <= 0) return;

        int dinero = tipo.ValorBase * cantidad;
        if (_cartera != null) _cartera.Ingresar(dinero);

        _pulso = 1f;
        Vendido?.Invoke(tipo, cantidad, dinero);
    }
}
