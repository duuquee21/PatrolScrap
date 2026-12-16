using UnityEngine;

// Una persona de pie: mira al coche cuando se acerca y le hace señas
public class PersonaAnimada : MonoBehaviour
{
    private static readonly string[] Gorros = { "Gorro_Sombrero", "Gorro_Turbante", "Gorro_Gorra" };
    private const float DistanciaSaludo = 130f;

    private ModeloPiezas _piezas;
    private float _fase;
    private float _saludo;      // 0 = brazos caídos, 1 = saludando

    public bool Saluda { get; set; } = true;

    public static PersonaAnimada Crear(GameObject prefab, Vector3 posicion, float giro, Transform padre)
    {
        GameObject objeto = ModeloPiezas.Crear(prefab, ModelosProvisionales.Persona, posicion, Quaternion.Euler(0f, giro, 0f), padre);
        return objeto.AddComponent<PersonaAnimada>();
    }

    private void Awake()
    {
        _piezas = new ModeloPiezas(transform);
        _fase = Random.value * 10f;

        int elegido = Random.Range(0, Gorros.Length);
        for (int i = 0; i < Gorros.Length; i++) _piezas.Mostrar(Gorros[i], i == elegido);
        _piezas.Mostrar("Mochila", Random.value < 0.6f);
    }

    private void Update()
    {
        Rigidbody coche = SitiosInteres.Coche;
        if (coche == null) return;

        Vector3 hacia = coche.position - transform.position;
        hacia.y = 0f;
        bool cerca = hacia.sqrMagnitude < DistanciaSaludo * DistanciaSaludo;

        if (cerca && hacia.sqrMagnitude > 1f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(hacia), 1f - Mathf.Exp(-4f * Time.deltaTime));

        _saludo = Mathf.MoveTowards(_saludo, cerca && Saluda ? 1f : 0f, 3f * Time.deltaTime);
        float t = Time.time * 7f + _fase;

        // Agita los dos brazos por encima de la cabeza: se ve de lejos
        _piezas.Girar("Brazo_D", Vector3.forward, _saludo * (145f + 25f * Mathf.Sin(t)));
        _piezas.Girar("Brazo_I", Vector3.forward, -_saludo * (145f - 25f * Mathf.Sin(t)));
        _piezas.Girar("Cuerpo", Vector3.forward, Mathf.Sin(t * 0.5f) * Mathf.Lerp(1f, 4f, _saludo));
        _piezas.Girar("Cabeza", Vector3.up, (1f - _saludo) * 20f * Mathf.Sin(Time.time * 0.6f + _fase));
    }
}
