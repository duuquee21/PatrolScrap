using UnityEngine;
using UnityEngine.InputSystem;

// Vibración del mando: roce con el suelo, derrape, turbo, golpes y aterrizajes.
// Se pone en el mismo objeto que el coche (el que tiene Rigidbody y SuspensionCoche).
// Motor grave = vibración fuerte y lenta (golpes). Motor agudo = vibración fina (roce, arena).
[RequireComponent(typeof(Rigidbody), typeof(SuspensionCoche))]
public class VibracionMando : MonoBehaviour
{
    [Header("General")]
    [SerializeField] private bool _activa = true;
    [SerializeField, Range(0f, 1f)] private float _intensidadGeneral = 1f;

    [Header("Roce con el suelo")]
    [SerializeField] private float _velocidadReferencia = 25f;               // m/s a los que el roce llega al máximo
    [SerializeField] private float _velocidadMinimaRoce = 1.5f;              // por debajo no vibra
    [SerializeField, Range(0f, 1f)] private float _roceGrave = 0.10f;
    [SerializeField, Range(0f, 1f)] private float _roceAgudo = 0.20f;

    [Header("Derrape")]
    [SerializeField] private float _derrapeMinimo = 2f;                      // m/s de deslizamiento lateral para empezar
    [SerializeField] private float _derrapeMaximo = 10f;
    [SerializeField, Range(0f, 1f)] private float _derrapeGrave = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _derrapeAgudo = 0.45f;

    [Header("Turbo")]
    [SerializeField, Range(0f, 1f)] private float _turboGrave = 0.30f;
    [SerializeField, Range(0f, 1f)] private float _turboAgudo = 0.10f;

    [Header("Golpes")]
    [SerializeField] private float _golpeMinimo = 3f;                        // m/s de velocidad relativa para notarlo
    [SerializeField] private float _golpeMaximo = 15f;                       // m/s para el golpe más fuerte
    [SerializeField] private float _duracionGolpe = 0.30f;
    [SerializeField] private float _tiempoEntreGolpes = 0.08f;

    [Header("Aterrizajes")]
    [SerializeField] private float _tiempoAireMinimo = 0.25f;                // s en el aire para que cuente como salto
    [SerializeField] private float _caidaMinima = 4f;                        // m/s de caída para notarlo
    [SerializeField] private float _caidaMaxima = 14f;

    private Rigidbody _cuerpo;
    private SuspensionCoche _suspension;
    private EntradaCoche _entrada;
    private MotorCoche _motor;

    private float _pulsoGrave;
    private float _pulsoAgudo;
    private float _duracionPulso = 0.3f;
    private float _ultimoGolpe;
    private float _tiempoAire;
    private float _caidaVertical;
    private int _ruedasEnSuelo;

    private void Awake()
    {
        _cuerpo = GetComponent<Rigidbody>();
        _suspension = GetComponent<SuspensionCoche>();
        _entrada = GetComponent<EntradaCoche>();
        _motor = GetComponent<MotorCoche>();
    }

    private void OnDisable() => Silenciar();
    private void OnDestroy() => Silenciar();
    private void OnApplicationFocus(bool enfocada) { if (!enfocada) Silenciar(); }

    private void FixedUpdate()
    {
        int enSuelo = 0;
        foreach (DatosRueda rueda in _suspension.Ruedas)
        {
            if (rueda.EstaEnSuelo) enSuelo++;
        }

        if (enSuelo == 0)
        {
            _tiempoAire += Time.fixedDeltaTime;
            _caidaVertical = Mathf.Max(0f, -_cuerpo.linearVelocity.y);
        }
        else
        {
            // Acabamos de tocar suelo tras un salto largo: pulso de aterrizaje
            if (_ruedasEnSuelo == 0 && _tiempoAire >= _tiempoAireMinimo && _caidaVertical >= _caidaMinima)
            {
                float t = Mathf.InverseLerp(_caidaMinima, _caidaMaxima, _caidaVertical);
                Pulso(Mathf.Lerp(0.4f, 1f, t), Mathf.Lerp(0.2f, 0.7f, t));
            }
            _tiempoAire = 0f;
        }

        _ruedasEnSuelo = enSuelo;
    }

    private void OnCollisionEnter(Collision colision)
    {
        if (Time.time - _ultimoGolpe < _tiempoEntreGolpes) return;

        float velocidad = colision.relativeVelocity.magnitude;
        if (velocidad < _golpeMinimo) return;

        float t = Mathf.InverseLerp(_golpeMinimo, _golpeMaximo, velocidad);
        Pulso(Mathf.Lerp(0.3f, 1f, t), Mathf.Lerp(0.2f, 0.9f, t));
        _ultimoGolpe = Time.time;
    }

    // Para lo que se rompe sin choque físico (los cactus). intensidad de 0 a 1
    public void Golpe(float intensidad)
    {
        if (Time.time - _ultimoGolpe < _tiempoEntreGolpes) return;
        Pulso(Mathf.Lerp(0.2f, 1f, intensidad), Mathf.Lerp(0.2f, 0.9f, intensidad));
        _ultimoGolpe = Time.time;
    }

    private void Update()
    {
        Gamepad mando = Gamepad.current;
        if (mando == null) return;

        // En pausa, sin vibración
        if (!_activa || Time.timeScale <= 0.01f)
        {
            mando.SetMotorSpeeds(0f, 0f);
            return;
        }

        // Los golpes se apagan solos
        float paso = Time.unscaledDeltaTime / Mathf.Max(0.01f, _duracionPulso);
        _pulsoGrave = Mathf.MoveTowards(_pulsoGrave, 0f, paso);
        _pulsoAgudo = Mathf.MoveTowards(_pulsoAgudo, 0f, paso);

        float grave = _pulsoGrave;
        float agudo = _pulsoAgudo;

        Vector3 velocidad = _cuerpo.linearVelocity;
        float rapidez = new Vector3(velocidad.x, 0f, velocidad.z).magnitude;

        if (_ruedasEnSuelo > 0)
        {
            // Roce: crece con la velocidad, con un poco de ruido para que parezca arena irregular
            if (rapidez > _velocidadMinimaRoce)
            {
                float v = Mathf.Clamp01(rapidez / _velocidadReferencia);
                float ruido = 0.7f + 0.3f * Mathf.PerlinNoise(Time.time * 18f, 0.5f);
                grave = Mathf.Max(grave, _roceGrave * v * ruido);
                agudo = Mathf.Max(agudo, _roceAgudo * v * ruido);
            }

            // Derrape: deslizamiento lateral
            float lateral = Mathf.Abs(Vector3.Dot(velocidad, transform.right));
            if (lateral > _derrapeMinimo)
            {
                float d = Mathf.InverseLerp(_derrapeMinimo, _derrapeMaximo, lateral);
                grave = Mathf.Max(grave, _derrapeGrave * d);
                agudo = Mathf.Max(agudo, _derrapeAgudo * d);
            }
        }

        // Turbo
        if (_motor != null && _motor.TurboActivo)
        {
            grave = Mathf.Max(grave, _turboGrave);
            agudo = Mathf.Max(agudo, _turboAgudo);
        }

        mando.SetMotorSpeeds(
            Mathf.Clamp01(grave * _intensidadGeneral),
            Mathf.Clamp01(agudo * _intensidadGeneral));
    }

    private void Pulso(float grave, float agudo)
    {
        _pulsoGrave = Mathf.Max(_pulsoGrave, grave);
        _pulsoAgudo = Mathf.Max(_pulsoAgudo, agudo);
        _duracionPulso = _duracionGolpe;
    }

    private static void Silenciar()
    {
        foreach (Gamepad mando in Gamepad.all)
        {
            mando.SetMotorSpeeds(0f, 0f);
        }
    }
}
