using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Los coches que has remolcado hasta la tienda. Esperan aparcados junto al puesto hasta que tengas las piezas.
// TiendaModo enseña el primero y llama a Arreglar
public class EncargosTaller : MonoBehaviour
{
    [Header("Pago")]
    [SerializeField] private float _multiplicadorPiezas = 1.5f;   // sobre su valor habitual
    [SerializeField] private int _pagoRemolque = 30;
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

    public event Action Cambiado;

    public bool HayEncargo => _coches.Count > 0;

    private void Awake()
    {
        _tienda = FindFirstObjectByType<TiendaDestino>();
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

    // "metal 3/3  ·  goma 1/2"
    public string Detalle()
    {
        if (!HayEncargo) return "";
        StringBuilder texto = new StringBuilder();
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita)
        {
            if (texto.Length > 0) texto.Append("  ·  ");
            texto.Append(par.Key.Nombre.ToLower()).Append(' ')
                 .Append(Mathf.Min(_tienda.Cantidad(par.Key), par.Value)).Append('/').Append(par.Value);
        }
        return texto.ToString();
    }

    public int Pago()
    {
        if (!HayEncargo) return 0;
        float valor = 0f;
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita) valor += par.Key.ValorBase * par.Value;
        float distancia = Mathf.Min(_pagoMaximoDistancia, _coches[0].Recorrido * _pagoPorMetro);
        return Mathf.RoundToInt(valor * _multiplicadorPiezas + _pagoRemolque + distancia);
    }

    public bool PuedeArreglar()
    {
        if (!HayEncargo) return false;
        foreach (KeyValuePair<MaterialChatarra, int> par in _coches[0].Necesita)
        {
            if (_tienda.Cantidad(par.Key) < par.Value) return false;
        }
        return true;
    }

    public void Arreglar()
    {
        if (!PuedeArreglar()) return;

        CocheAveriado coche = _coches[0];
        int pago = Pago();
        _coches.RemoveAt(0);   // antes de tocar el stock: la tienda se redibuja con cada cambio

        foreach (KeyValuePair<MaterialChatarra, int> par in coche.Necesita) _tienda.TryQuitar(par.Key, par.Value);
        if (SitiosInteres.Cartera != null) SitiosInteres.Cartera.Ingresar(pago);
        coche.Arreglar();
        Cambiado?.Invoke();
    }
}
