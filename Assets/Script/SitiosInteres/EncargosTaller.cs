using System;
using System.Collections.Generic;
using UnityEngine;

// Los coches que has remolcado hasta la tienda. Esperan aparcados junto al puesto hasta que traigas las piezas.
// Al entregarlo cobras el remolque. Cuando llegas a la tienda con las piezas en el maletero, TiendaModo te deja
// arreglarlo y cobras el arreglo. Si el aparcamiento está lleno, no se aceptan más hasta que arregles alguno
public class EncargosTaller : MonoBehaviour
{
    [Header("Pago")]
    [SerializeField] private float _multiplicadorPiezas = 1.5f;   // arreglo: sobre el valor habitual de las piezas
    [SerializeField] private int _pagoRemolque = 30;              // se cobra al entregarlo, haya piezas o no
    [SerializeField] private float _pagoPorMetro = 0.06f;         // por cada metro remolcado
    [SerializeField] private int _pagoMaximoDistancia = 90;

    [Header("Aparcamiento (m desde el puesto: derecha de la imagen, hacia delante)")]
    [SerializeField] private Vector2[] _plazas =
    {
        new Vector2(6.2f, 1.5f), new Vector2(-6.5f, 1.5f), new Vector2(-10f, 0f), new Vector2(9.6f, 0f)
    };
    [SerializeField] private float _separacionCoche = 4f;         // m: no se aparca encima del coche del jugador

    private readonly List<CocheAveriado> _coches = new List<CocheAveriado>();
    private TiendaDestino _tienda;
    private InventarioCoche _maletero;

    public event Action Cambiado;

    public bool HayEncargo => _coches.Count > 0;

    private void Awake()
    {
        _tienda = FindFirstObjectByType<TiendaDestino>();
        _maletero = FindFirstObjectByType<InventarioCoche>();
    }

    // Lo que te pagan nada más dejarlo en la tienda
    public int PagoRemolque(CocheAveriado coche)
    {
        float distancia = Mathf.Min(_pagoMaximoDistancia, coche.Recorrido * _pagoPorMetro);
        return Mathf.RoundToInt(_pagoRemolque + distancia);
    }

    // false si no queda sitio para aparcar
    public bool Recibir(CocheAveriado coche)
    {
        if (_tienda == null) return false;

        Vector3 frente = Vector3.ProjectOnPlane(_tienda.transform.forward, Vector3.up).normalized;
        Vector3 derecha = Vector3.Cross(Vector3.up, -frente);

        foreach (Vector2 plaza in _plazas)
        {
            Vector3 punto = _tienda.transform.position + derecha * plaza.x + frente * plaza.y;
            if (!Libre(punto)) continue;

            coche.transform.SetParent(transform, true);
            if (coche.Dueno != null) coche.Dueno.transform.SetParent(transform, true);
            coche.Aparcar(punto, Quaternion.LookRotation(frente) * Quaternion.Euler(0f, plaza.x > 0f ? -25f : 25f, 0f));
            _coches.Add(coche);

            int pago = PagoRemolque(coche);
            if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(pago);
            SitiosInteres.Avisar(UiMinima.Verde, IconoMapa.Coche, "+" + pago + UiMinima.Moneda);

            Cambiado?.Invoke();
            return true;
        }
        return false;
    }

    private bool Libre(Vector3 punto)
    {
        if (Distancia(punto, SitiosInteres.Coche.position) < _separacionCoche) return false;
        foreach (CocheAveriado coche in _coches)
        {
            if (Distancia(punto, coche.transform.position) < 2.5f) return false;
        }
        return true;
    }

    private static float Distancia(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }

    // ---------- Lo que enseña la tienda ----------

    // Para una FilaIconos: [metal] 3/3   [goma] 1/2
    public object[] Detalle()
    {
        List<object> partes = new List<object>();
        if (!HayEncargo) return partes.ToArray();
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita)
        {
            if (partes.Count > 0) partes.Add("  ");
            partes.Add(UiMinima.Material(par.Key));
            partes.Add(Mathf.Min(EnMaletero(par.Key), par.Value) + "/" + par.Value);
        }
        return partes.ToArray();
    }

    public int Pago()
    {
        if (!HayEncargo) return 0;
        float valor = 0f;
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita) valor += par.Key.ValorBase * par.Value;
        return Mathf.RoundToInt(valor * _multiplicadorPiezas);   // el remolque ya se cobró al entregarlo
    }

    private int EnMaletero(MaterialChatarra material) => _maletero != null ? _maletero.Cantidad(material) : 0;

    public bool PuedeArreglar()
    {
        if (!HayEncargo) return false;
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita)
        {
            if (EnMaletero(par.Key) < par.Value) return false;
        }
        return true;
    }

    public void Arreglar()
    {
        if (!PuedeArreglar()) return;

        CocheAveriado coche = _coches[0];
        int pago = Pago();
        _coches.RemoveAt(0);   // antes de tocar el maletero: la tienda se redibuja con cada cambio

        foreach (KeyValuePair<MaterialChatarra, int> par in coche.Necesita) _maletero.TryQuitar(par.Key, par.Value);
        if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(pago);
        coche.Arreglar();
        Cambiado?.Invoke();
    }
}
