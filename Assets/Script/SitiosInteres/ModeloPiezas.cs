using System;
using System.Collections.Generic;
using UnityEngine;

// Anima un modelo hecho de piezas sueltas con nombre (patas, alas, ruedas...), sin huesos.
// Los giros se dan en los ejes del modelo entero (X derecha, Y arriba, Z delante), así que da igual
// cómo venga orientada cada pieza del .fbx
public class ModeloPiezas
{
    private class Pieza
    {
        public Transform Objeto;
        public Quaternion Reposo;        // giro local sin animar
        public Quaternion Padre;         // giro del padre respecto a la raíz, sin animar
    }

    private readonly Dictionary<string, Pieza> _piezas = new Dictionary<string, Pieza>(StringComparer.OrdinalIgnoreCase);

    public readonly Transform Raiz;

    public ModeloPiezas(Transform raiz)
    {
        Raiz = raiz;
        Quaternion inversa = Quaternion.Inverse(raiz.rotation);

        foreach (Transform objeto in raiz.GetComponentsInChildren<Transform>(true))
        {
            if (objeto == raiz || _piezas.ContainsKey(objeto.name)) continue;
            _piezas.Add(objeto.name, new Pieza
            {
                Objeto = objeto,
                Reposo = objeto.localRotation,
                Padre = inversa * objeto.parent.rotation
            });
        }
    }

    // null si el modelo no tiene esa pieza
    public Transform Buscar(string nombre)
    {
        return _piezas.TryGetValue(nombre, out Pieza pieza) ? pieza.Objeto : null;
    }

    public void Girar(string nombre, Vector3 eje, float grados)
    {
        if (!_piezas.TryGetValue(nombre, out Pieza pieza)) return;
        Vector3 local = Quaternion.Inverse(pieza.Padre) * eje;
        pieza.Objeto.localRotation = Quaternion.AngleAxis(grados, local) * pieza.Reposo;
    }

    public void Mostrar(string nombre, bool visible)
    {
        if (_piezas.TryGetValue(nombre, out Pieza pieza)) pieza.Objeto.gameObject.SetActive(visible);
    }

    // Crea el modelo: el prefab si lo hay y, si no, el provisional hecho por código
    public static GameObject Crear(GameObject prefab, Func<GameObject> provisional, Vector3 posicion, Quaternion giro, Transform padre)
    {
        GameObject objeto = prefab != null ? UnityEngine.Object.Instantiate(prefab) : provisional();
        objeto.transform.SetParent(padre, false);
        objeto.transform.SetPositionAndRotation(posicion, giro);
        return objeto;
    }
}
