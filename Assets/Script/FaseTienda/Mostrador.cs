using System;
using System.Collections.Generic;
using UnityEngine;

public enum ResultadoAtencion { Vendido, Rechazado, SeMarcha }

// Un tipo de cliente: solo datos. [Serializable] hace que Unity lo muestre y lo guarde en el Inspector
[Serializable]
public class PerfilCliente
{
    [SerializeField] private string _nombre = "Normal";
    [SerializeField] private Color _color = Color.gray;
    [SerializeField, Min(0.1f)] private float _peso = 1f;                       // más peso = aparece más a menudo
    [SerializeField, Range(0.3f, 2f)] private float _ofertaMinima = 0.9f;       // multiplica el precio base
    [SerializeField, Range(0.3f, 2f)] private float _ofertaMaxima = 1.1f;
    [SerializeField, Range(1f, 2f)] private float _margenMinimo = 1.05f;        // límite oculto = oferta × margen
    [SerializeField, Range(1f, 2f)] private float _margenMaximo = 1.25f;
    [SerializeField, Min(1)] private int _maximoUnidades = 5;
    [SerializeField] private string[] _frases = { "Buenas." };

    public string Nombre => _nombre;
    public Color Color => _color;
    public float Peso => _peso;
    public float OfertaMinima => _ofertaMinima;
    public float OfertaMaxima => _ofertaMaxima;
    public float MargenMinimo => _margenMinimo;
    public float MargenMaximo => _margenMaximo;
    public int MaximoUnidades => _maximoUnidades;
    public string[] Frases => _frases;

    public PerfilCliente() { }

    public PerfilCliente(string nombre, Color color, float peso, float ofertaMin, float ofertaMax,
                         float margenMin, float margenMax, int maximoUnidades, string[] frases)
    {
        _nombre = nombre;
        _color = color;
        _peso = peso;
        _ofertaMinima = ofertaMin;
        _ofertaMaxima = ofertaMax;
        _margenMinimo = margenMin;
        _margenMaximo = margenMax;
        _maximoUnidades = maximoUnidades;
        _frases = frases;
    }
}

// Lo que pide un cliente. Es un struct: unos pocos datos que se copian, sin necesidad de clase
public struct Peticion
{
    public PerfilCliente Perfil;
    public MaterialChatarra Material;
    public int Cantidad;
    public int PrecioUnidad;   // lo que ofrece ahora por cada unidad
    public int PrecioLimite;   // lo máximo que pagaría. Oculto: el jugador no lo ve
    public string Frase;

    public int Total => PrecioUnidad * Cantidad;
}

public class Mostrador : MonoBehaviour
{
    [Header("Referencias (si se dejan vacías, se buscan solas)")]
    [SerializeField] private TiendaDestino _tienda;
    [SerializeField] private Cartera _cartera;

    [Header("Tarde")]
    [SerializeField] private int _clientesPorTarde = 5;

    [Header("Contraoferta")]
    [SerializeField, Range(0.05f, 0.5f)] private float _subidaPorPeticion = 0.15f;   // 0.15 = pides un 15 % más

    [Header("Tipos de cliente")]
    [SerializeField] private List<PerfilCliente> _tipos = PerfilesPorDefecto();

    private int _restantes;
    private bool _hayCliente;
    private Peticion _actual;

    public int ClientesRestantes => _restantes;
    public float SubidaPorPeticion => _subidaPorPeticion;

    public event Action<Peticion> ClienteNuevo;
    public event Action<Peticion> PrecioCambiado;               // el cliente ha aceptado pagar más
    public event Action<ResultadoAtencion, int> Atendido;       // qué ha pasado y dinero ganado
    public event Action TardeTerminada;

    private void Awake()
    {
        if (_tienda == null) _tienda = FindFirstObjectByType<TiendaDestino>();
        if (_cartera == null) _cartera = FindFirstObjectByType<Cartera>();

        // Por si la lista se ha quedado vacía en el Inspector
        if (_tipos == null || _tipos.Count == 0) _tipos = PerfilesPorDefecto();
    }

    // Los tres tipos de partida. Se pueden cambiar en el Inspector sin tocar código
    private static List<PerfilCliente> PerfilesPorDefecto()
    {
        return new List<PerfilCliente>
        {
            new PerfilCliente("Normal", new Color(0.30f, 0.42f, 0.55f), 5f, 0.9f, 1.1f, 1.05f, 1.25f, 5, new[]
            {
                "Buenas. Vengo a por material.",
                "A ver qué tienes hoy.",
                "¿Qué tal el negocio?"
            }),
            new PerfilCliente("Tacaño", new Color(0.65f, 0.25f, 0.18f), 3f, 0.55f, 0.85f, 1.0f, 1.1f, 5, new[]
            {
                "Está todo carísimo últimamente...",
                "Te doy lo justo, que no estoy para bromas.",
                "No sé yo si esto vale tanto."
            }),
            new PerfilCliente("Rico", new Color(0.72f, 0.50f, 0.05f), 2f, 1.15f, 1.5f, 1.2f, 1.6f, 2, new[]
            {
                "El dinero no es problema.",
                "Dame lo mejor que tengas.",
                "Cobra y no discutamos."
            })
        };
    }

    // Se llama al abrir la tienda
    public void Empezar()
    {
        _restantes = _clientesPorTarde;
        Siguiente();
    }

    // Llama al siguiente cliente, o termina la tarde si ya no quedan o no hay nada que vender
    public void Siguiente()
    {
        _hayCliente = false;

        if (_restantes <= 0 || !GenerarPeticion(out _actual))
        {
            TardeTerminada?.Invoke();
            return;
        }

        _hayCliente = true;
        ClienteNuevo?.Invoke(_actual);
    }

    public void Aceptar()
    {
        if (!_hayCliente) return;
        _hayCliente = false;
        _restantes--;

        if (_tienda.TryQuitar(_actual.Material, _actual.Cantidad))
        {
            _cartera.Ingresar(_actual.Total);
            Atendido?.Invoke(ResultadoAtencion.Vendido, _actual.Total);
        }
        else
        {
            // No debería pasar (la petición sale del stock), pero por si acaso
            Atendido?.Invoke(ResultadoAtencion.Rechazado, 0);
        }
    }

    public void Rechazar()
    {
        if (!_hayCliente) return;
        _hayCliente = false;
        _restantes--;

        Atendido?.Invoke(ResultadoAtencion.Rechazado, 0);
    }

    // Pides más dinero. Si cabe en el límite oculto, el cliente acepta; si no, se marcha
    public void PedirMas()
    {
        if (!_hayCliente) return;

        // Mínimo +1, para que con precios bajos la subida siempre se note
        int pedido = Mathf.Max(_actual.PrecioUnidad + 1, Mathf.RoundToInt(_actual.PrecioUnidad * (1f + _subidaPorPeticion)));

        if (pedido <= _actual.PrecioLimite)
        {
            _actual.PrecioUnidad = pedido;
            PrecioCambiado?.Invoke(_actual);
        }
        else
        {
            _hayCliente = false;
            _restantes--;
            Atendido?.Invoke(ResultadoAtencion.SeMarcha, 0);
        }
    }

    // Crea una petición a partir de lo que hay en stock. Devuelve false si no hay nada
    private bool GenerarPeticion(out Peticion peticion)
    {
        peticion = default;

        // Materiales con unidades en stock
        List<MaterialChatarra> disponibles = new List<MaterialChatarra>();
        foreach (KeyValuePair<MaterialChatarra, int> par in _tienda.Stock)
        {
            if (par.Value > 0) disponibles.Add(par.Key);
        }
        if (disponibles.Count == 0) return false;

        PerfilCliente perfil = ElegirPerfil();
        MaterialChatarra material = disponibles[UnityEngine.Random.Range(0, disponibles.Count)];

        // Nunca pide más de lo que tienes ni más de lo que pide este tipo de cliente
        // (el máximo de Random.Range con enteros es exclusivo, de ahí el +1)
        int tope = Mathf.Min(_tienda.Cantidad(material), perfil.MaximoUnidades);
        int cantidad = UnityEngine.Random.Range(1, tope + 1);

        // El precio depende del tipo: el Tacaño ofrece menos y el Rico más
        float factor = UnityEngine.Random.Range(perfil.OfertaMinima, perfil.OfertaMaxima);
        int precio = Mathf.Max(1, Mathf.RoundToInt(material.ValorBase * factor));

        // Su límite oculto: lo que ofrece multiplicado por un margen propio de su tipo
        float margen = UnityEngine.Random.Range(perfil.MargenMinimo, perfil.MargenMaximo);
        int limite = Mathf.Max(precio, Mathf.RoundToInt(precio * margen));

        peticion = new Peticion
        {
            Perfil = perfil,
            Material = material,
            Cantidad = cantidad,
            PrecioUnidad = precio,
            PrecioLimite = limite,
            Frase = perfil.Frases[UnityEngine.Random.Range(0, perfil.Frases.Length)]
        };
        return true;
    }

    // La ruleta: cada tipo ocupa un trozo proporcional a su peso
    private PerfilCliente ElegirPerfil()
    {
        float suma = 0f;
        foreach (PerfilCliente p in _tipos) suma += p.Peso;

        float tirada = UnityEngine.Random.Range(0f, suma);
        foreach (PerfilCliente p in _tipos)
        {
            tirada -= p.Peso;
            if (tirada <= 0f) return p;
        }
        return _tipos[_tipos.Count - 1];
    }
}