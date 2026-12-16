using System.Collections.Generic;
using UnityEngine;

// Los tornados de arena del mapa. Recorren el desierto sin acercarse a la base
public class GestorTornados : MonoBehaviour
{
    [SerializeField, Range(0, 8)] private int _cantidad = 3;
    [SerializeField] private AjustesTornado _ajustes = new AjustesTornado();

    private readonly List<Tornado> _tornados = new List<Tornado>();

    private void Start()
    {
        TerrenoArena terreno = FindFirstObjectByType<TerrenoArena>();
        if (terreno == null || SitiosInteres.Coche == null) return;

        Bounds limites = terreno.GetComponent<Collider>().bounds;
        for (int i = 0; i < _cantidad; i++)
        {
            GameObject objeto = new GameObject("Tornado");
            objeto.transform.SetParent(transform, false);
            Tornado tornado = objeto.AddComponent<Tornado>();
            tornado.Configurar(_ajustes, limites, SitiosInteres.Instancia.Base);
            MarcasMapa.Nueva(IconoMapa.Tornado, objeto.transform, Vector3.zero, SitiosInteres.Instancia.AlcanceBrujula, UiMinima.Rojo);
            _tornados.Add(tornado);
        }
    }

    public bool MasCercano(out Vector3 punto)
    {
        punto = Vector3.zero;
        float menor = float.MaxValue;
        foreach (Tornado tornado in _tornados)
        {
            float d = (tornado.transform.position - SitiosInteres.Coche.position).sqrMagnitude;
            if (d < menor) { menor = d; punto = tornado.transform.position; }
        }
        return _tornados.Count > 0;
    }
}
