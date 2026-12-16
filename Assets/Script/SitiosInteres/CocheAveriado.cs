using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Un coche que no arranca: capó abierto, le falta una rueda, sucio y echando humo.
// Guarda qué piezas necesita. Al arreglarlo queda como nuevo y se va conduciendo
public class CocheAveriado : MonoBehaviour
{
    public const float Morro = 1.75f;         // m del centro al enganche delantero
    public const float EntreEnganche = 2.8f;  // m del enganche al eje trasero: lo que lo hace girar al remolcarlo

    private const float RadioRueda = 0.3f;

    private static readonly int ColorBase = Shader.PropertyToID("_BaseColor");
    private static readonly string[] Ruedas = { "Rueda_DI", "Rueda_DD", "Rueda_TI", "Rueda_TD" };

    private ModeloPiezas _piezas;
    private BoxCollider _colision;
    private ParticleSystem _humo;
    private string _ruedaRota;
    private float _giroRuedas;
    private bool _arreglado;

    public PersonaAnimada Dueno { get; private set; }
    public List<KeyValuePair<MaterialChatarra, int>> Necesita { get; private set; }
    public float Recorrido { get; set; }      // m remolcado: cuanto más lejos estaba, más paga

    public static CocheAveriado Crear(Vector3 posicion, float giro, Transform padre)
    {
        GameObject objeto = ModeloPiezas.Crear(SitiosInteres.Instancia.PrefabCocheAveriado, ModelosProvisionales.CocheAveriado,
                                               posicion, Quaternion.Euler(0f, giro, 0f), padre);
        objeto.name = "CocheAveriado";

        // Una caja para todo el coche. La del prefab, si trae alguna, sobra
        foreach (Collider coll in objeto.GetComponentsInChildren<Collider>()) Destroy(coll);

        CocheAveriado coche = objeto.AddComponent<CocheAveriado>();
        coche.Preparar();
        return coche;
    }

    private void Preparar()
    {
        _piezas = new ModeloPiezas(transform);
        _colision = gameObject.AddComponent<BoxCollider>();
        _colision.center = new Vector3(0f, 0.75f, 0f);
        _colision.size = new Vector3(1.6f, 1.4f, 3.4f);

        Necesita = ElegirPiezas();

        _ruedaRota = Ruedas[Random.Range(0, 2)];   // una de las delanteras, que es la que se ve
        _piezas.Mostrar(_ruedaRota, false);
        _piezas.Girar("Capo", Vector3.right, -55f);
        Ensuciar(true);
        _humo = Efectos.Humo(transform, new Vector3(0f, 0.9f, 1.1f), new Color(0.35f, 0.33f, 0.32f, 0.55f), 9f, 2.2f, 1.8f, 0.9f, 0.25f);

        Vector3 lado = transform.position + transform.right * 2.1f + transform.forward * 0.8f;
        if (SitiosInteres.Suelo(lado.x, lado.z, out RaycastHit golpe)) lado = golpe.point;
        Dueno = PersonaAnimada.Crear(SitiosInteres.Instancia.PrefabPersona, lado, 0f, transform.parent);
    }

    // Dos materiales distintos, de 1 a 3 unidades de cada uno
    private static List<KeyValuePair<MaterialChatarra, int>> ElegirPiezas()
    {
        List<MaterialChatarra> posibles = new List<MaterialChatarra>(SitiosInteres.Instancia.Piezas);
        List<KeyValuePair<MaterialChatarra, int>> lista = new List<KeyValuePair<MaterialChatarra, int>>();
        for (int i = 0; i < 2 && posibles.Count > 0; i++)
        {
            int indice = Random.Range(0, posibles.Count);
            lista.Add(new KeyValuePair<MaterialChatarra, int>(posibles[indice], Random.Range(1, 4)));
            posibles.RemoveAt(indice);
        }
        return lista;
    }

    // Oscurece y tiñe de polvo cada material, sin tocar los originales
    private void Ensuciar(bool sucio)
    {
        Color polvo = new Color(0.62f, 0.50f, 0.36f);
        MaterialPropertyBlock bloque = new MaterialPropertyBlock();

        foreach (Renderer render in GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] materiales = render.sharedMaterials;
            for (int i = 0; i < materiales.Length; i++)
            {
                if (materiales[i] == null || !materiales[i].HasProperty(ColorBase)) continue;
                if (!sucio)
                {
                    render.SetPropertyBlock(null, i);
                    continue;
                }
                Color original = materiales[i].GetColor(ColorBase);
                Color manchado = Color.Lerp(original * 0.7f, polvo * 0.75f, 0.45f);
                manchado.a = original.a;
                bloque.SetColor(ColorBase, manchado);
                render.SetPropertyBlock(bloque, i);
            }
        }
    }

    // Mientras lo remolcas no choca con nada: lo mueve el código, no la física
    public void PonerEnMarcha(bool enMarcha)
    {
        _colision.enabled = !enMarcha;
        if (Dueno != null) Dueno.gameObject.SetActive(!enMarcha);   // el dueño va dentro
    }

    // Coloca el coche con el dueño al lado
    public void Aparcar(Vector3 posicion, Quaternion giro)
    {
        if (SitiosInteres.Suelo(posicion.x, posicion.z, out RaycastHit golpe)) posicion = golpe.point;
        transform.SetPositionAndRotation(posicion, giro);
        PonerEnMarcha(false);

        if (Dueno == null) return;
        Vector3 lado = posicion + transform.right * 2.1f + transform.forward * 0.8f;
        if (SitiosInteres.Suelo(lado.x, lado.z, out golpe)) lado = golpe.point;
        Dueno.transform.position = lado;
    }

    public void GirarRuedas(float metros)
    {
        _giroRuedas += metros / RadioRueda * Mathf.Rad2Deg;
        foreach (string rueda in Ruedas) _piezas.Girar(rueda, Vector3.right, _giroRuedas);
    }

    // Lo deja como nuevo y se marcha hacia donde mira
    public void Arreglar()
    {
        if (_arreglado) return;
        _arreglado = true;
        StartCoroutine(ArreglarYMarcharse());
    }

    private IEnumerator ArreglarYMarcharse()
    {
        _humo.Stop();
        Ensuciar(false);
        _piezas.Mostrar(_ruedaRota, true);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
        {
            _piezas.Girar("Capo", Vector3.right, -55f * (1f - t));
            transform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        _piezas.Girar("Capo", Vector3.right, 0f);
        transform.localScale = Vector3.one;

        if (Dueno != null)
        {
            Dueno.Saluda = false;
            yield return new WaitForSecondsRealtime(0.4f);
            Destroy(Dueno.gameObject);
        }
        _colision.enabled = false;

        // Acelera y desaparece cuando ya está lejos
        float velocidad = 0f;
        for (float tiempo = 0f; tiempo < 9f; tiempo += Time.deltaTime)
        {
            velocidad = Mathf.MoveTowards(velocidad, 14f, 5f * Time.deltaTime);
            Vector3 punto = transform.position + transform.forward * (velocidad * Time.deltaTime);
            if (SitiosInteres.Suelo(punto.x, punto.z, out RaycastHit golpe))
            {
                punto = golpe.point;
                Vector3 delante = Vector3.ProjectOnPlane(transform.forward, golpe.normal);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(delante, golpe.normal), 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
            transform.position = punto;
            GirarRuedas(velocidad * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
