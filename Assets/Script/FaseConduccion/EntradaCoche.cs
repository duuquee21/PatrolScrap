using UnityEngine;
using UnityEngine.InputSystem;

// Lee teclado y mando y los convierte en cuatro cosas que usa el resto del coche:
// acelerador, dirección, freno de mano y turbo. Si hay teclado y mando a la vez, gana el que más empuje
public class EntradaCoche : MonoBehaviour
{
    [Header("Suavizado (unidades por segundo)")]
    [SerializeField] private float _velocidadAcelerador = 3f;
    [SerializeField] private float _velocidadDireccion = 4f;

    [Header("Mando")]
    [SerializeField, Range(0f, 0.5f)] private float _zonaMuertaGatillos = 0.05f;   // los gatillos por debajo de esto no cuentan
    [SerializeField, Range(0f, 0.5f)] private float _zonaMuertaStick = 0.15f;      // el stick por debajo de esto no cuenta (evita que el coche gire solo)

    [Header("Ayuda (déjalo apagado en el juego final)")]
    [SerializeField] private bool _mostrarDiagnostico = false;   // escribe en pantalla qué mandos detecta Unity y qué valores leen

    public float Acelerador { get; private set; }   // -1 (freno/marcha atrás) a 1 (acelerar)
    public float Direccion { get; private set; }    // -1 (izquierda) a 1 (derecha)
    public bool Bloqueada { get; set; }
    public bool FrenoMano { get; private set; }
    public bool Turbo { get; private set; }

    private string _textoDiagnostico = "";

    private void Update()
    {
        float objetivoAcelerador = 0f;
        float objetivoDireccion = 0f;
        bool frenoMano = false;
        bool turbo = false;

        // --- Teclado: WASD o flechas, espacio = freno de mano, mayúsculas = turbo ---
        Keyboard teclado = Keyboard.current;
        if (teclado != null)
        {
            if (teclado.wKey.isPressed || teclado.upArrowKey.isPressed) objetivoAcelerador += 1f;
            if (teclado.sKey.isPressed || teclado.downArrowKey.isPressed) objetivoAcelerador -= 1f;
            if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed) objetivoDireccion += 1f;
            if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed) objetivoDireccion -= 1f;

            frenoMano |= teclado.spaceKey.isPressed;
            turbo |= teclado.leftShiftKey.isPressed;
        }

        // --- Mandos: se miran todos los conectados, no solo el último que se tocó ---
        // RT acelera, LT frena/marcha atrás, stick izquierdo o cruceta giran,
        // A (Xbox) / X (PlayStation) o RB = turbo, B (Xbox) / Círculo (PlayStation) o LB = freno de mano
        foreach (Gamepad mando in Gamepad.all)
        {
            float gatillos = Mathf.Clamp(
                ConZonaMuerta(mando.rightTrigger.ReadValue(), _zonaMuertaGatillos)
                - ConZonaMuerta(mando.leftTrigger.ReadValue(), _zonaMuertaGatillos), -1f, 1f);
            objetivoAcelerador = Mayor(objetivoAcelerador, gatillos);

            float stick = ConZonaMuerta(mando.leftStick.ReadValue().x, _zonaMuertaStick);
            float cruceta = mando.dpad.ReadValue().x;
            objetivoDireccion = Mayor(objetivoDireccion, stick);
            objetivoDireccion = Mayor(objetivoDireccion, cruceta);

            turbo |= mando.buttonSouth.isPressed || mando.rightShoulder.isPressed;
            frenoMano |= mando.buttonEast.isPressed || mando.leftShoulder.isPressed;
        }

        // --- Mandos genéricos que Unity no reconoce como mando (volantes, joysticks, algunos mandos baratos) ---
        foreach (Joystick joystick in Joystick.all)
        {
            Vector2 stick = joystick.stick.ReadValue();
            objetivoDireccion = Mayor(objetivoDireccion, ConZonaMuerta(stick.x, _zonaMuertaStick));
            objetivoAcelerador = Mayor(objetivoAcelerador, ConZonaMuerta(stick.y, _zonaMuertaStick));
            turbo |= joystick.trigger.isPressed;
        }

        if (_mostrarDiagnostico) ActualizarDiagnostico(objetivoAcelerador, objetivoDireccion, frenoMano, turbo);

        if (Bloqueada)
        {
            objetivoAcelerador = 0f;
            objetivoDireccion = 0f;
            frenoMano = false;
            turbo = false;
        }

        FrenoMano = frenoMano;
        Turbo = turbo;
        Acelerador = Mathf.MoveTowards(Acelerador, objetivoAcelerador, _velocidadAcelerador * Time.deltaTime);
        Direccion = Mathf.MoveTowards(Direccion, objetivoDireccion, _velocidadDireccion * Time.deltaTime);
    }

    // Se queda con el valor que más empuja (da igual el signo)
    private static float Mayor(float actual, float nuevo)
    {
        return Mathf.Abs(nuevo) > Mathf.Abs(actual) ? nuevo : actual;
    }

    // Por debajo de la zona muerta es 0; por encima se reescala para que siga llegando a 1
    private static float ConZonaMuerta(float valor, float zona)
    {
        float magnitud = Mathf.Abs(valor);
        if (magnitud <= zona) return 0f;
        return Mathf.Sign(valor) * Mathf.InverseLerp(zona, 1f, magnitud);
    }

    // ---------- Diagnóstico ----------

    private void ActualizarDiagnostico(float acelerador, float direccion, bool frenoMano, bool turbo)
    {
        string texto = "Mandos: " + Gamepad.all.Count + "   Joysticks: " + Joystick.all.Count + "\n";
        foreach (Gamepad mando in Gamepad.all) texto += "  " + mando.displayName + " (" + mando.layout + ")\n";
        foreach (Joystick joystick in Joystick.all) texto += "  " + joystick.displayName + " (" + joystick.layout + ")\n";
        texto += "Acelerador " + acelerador.ToString("0.00") + "   Dirección " + direccion.ToString("0.00")
               + "   Freno mano " + frenoMano + "   Turbo " + turbo;
        _textoDiagnostico = texto;
    }

    private void OnGUI()
    {
        if (!_mostrarDiagnostico) return;
        GUI.Label(new Rect(12f, 12f, 700f, 120f), _textoDiagnostico);
    }
}
