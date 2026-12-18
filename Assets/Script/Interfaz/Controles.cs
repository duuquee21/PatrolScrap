using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;

// Lo que puede hacer el jugador fuera de conducir (conducir lo lee EntradaCoche)
public enum Accion
{
    Soltar,        // soltar el coche remolcado
    Mapa,          // abrir y cerrar el mapa grande
    Cerrar,        // cerrar el mapa
    Marcar,        // poner una marca en el mapa
    Quitar,        // quitar la marca
    Zoom,          // solo icono: rueda o gatillos
    Mover,         // solo icono: arrastrar o stick
    Vender,        // vender todo el maletero en la tienda
    Gasolina,      // repostar en la tienda
    Arreglar,      // arreglar el coche del taller
    EstiloHud
}

public enum Dispositivo { Teclado, Xbox, PlayStation }

// Teclas, botones e iconos en un solo sitio: el icono que se enseña es siempre el de la tecla que funciona.
// Mira qué has tocado lo último (teclado y ratón, o mando, y de qué marca) y avisa al cambiar
public static class Controles
{
    private const string Carpeta = "UI_Controles/";

    private class Asignacion
    {
        public Key[] Teclas = new Key[0];
        public Func<Gamepad, ButtonControl> Boton;      // null = sin botón de mando
        public string Teclado, Xbox, PlayStation;       // iconos; varios separados por espacios
    }

    private static readonly Dictionary<Accion, Asignacion> Tabla = new Dictionary<Accion, Asignacion>
    {
        { Accion.Soltar,      new Asignacion { Teclas = new[] { Key.E }, Boton = m => m.buttonNorth, Teclado = "keyboard_e", Xbox = "xbox_button_color_y", PlayStation = "playstation_button_color_triangle" } },
        { Accion.Mapa,        new Asignacion { Teclas = new[] { Key.M }, Boton = m => m.selectButton, Teclado = "keyboard_m", Xbox = "xbox_button_view", PlayStation = "playstation5_button_create" } },
        { Accion.Cerrar,      new Asignacion { Teclas = new[] { Key.Escape }, Boton = m => m.buttonEast, Teclado = "keyboard_escape", Xbox = "xbox_button_color_b", PlayStation = "playstation_button_color_circle" } },
        { Accion.Marcar,      new Asignacion { Teclas = new[] { Key.Enter }, Boton = m => m.buttonSouth, Teclado = "mouse_left", Xbox = "xbox_button_color_a", PlayStation = "playstation_button_color_cross" } },
        { Accion.Quitar,      new Asignacion { Teclas = new[] { Key.Backspace }, Boton = m => m.buttonWest, Teclado = "keyboard_backspace", Xbox = "xbox_button_color_x", PlayStation = "playstation_button_color_square" } },
        { Accion.Zoom,        new Asignacion { Teclado = "mouse_scroll", Xbox = "xbox_lt xbox_rt", PlayStation = "playstation_trigger_l2 playstation_trigger_r2" } },
        { Accion.Mover,       new Asignacion { Teclado = "mouse_move", Xbox = "xbox_stick_l", PlayStation = "playstation_stick_l" } },
        // En la tienda se sigue con las manos en el coche: A y RB son el turbo, así que no se usan aquí
        { Accion.Vender,      new Asignacion { Teclas = new[] { Key.E }, Boton = m => m.buttonWest, Teclado = "keyboard_e", Xbox = "xbox_button_color_x", PlayStation = "playstation_button_color_square" } },
        { Accion.Gasolina,    new Asignacion { Teclas = new[] { Key.G }, Boton = m => m.buttonNorth, Teclado = "keyboard_g", Xbox = "xbox_button_color_y", PlayStation = "playstation_button_color_triangle" } },
        { Accion.Arreglar,    new Asignacion { Teclas = new[] { Key.R }, Boton = m => m.dpad.up, Teclado = "keyboard_r", Xbox = "xbox_dpad_up", PlayStation = "playstation_dpad_up" } },
        { Accion.EstiloHud,   new Asignacion { Teclas = new[] { Key.F3 }, Teclado = "keyboard_f3" } },
    };

    private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

    public static Dispositivo Actual { get; private set; } = Dispositivo.Teclado;
    public static bool ConMando => Actual != Dispositivo.Teclado;
    public static event Action Cambiado;

    // Para marcar que algo no se puede o se ha perdido
    public static Sprite Cruz => Cargar("flair_cross");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        Sprites.Clear();
        Cambiado = null;
        Actual = Dispositivo.Teclado;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        GameObject objeto = new GameObject("Controles") { hideFlags = HideFlags.HideInHierarchy };
        UnityEngine.Object.DontDestroyOnLoad(objeto);
        objeto.AddComponent<Vigilante>();
    }

    // ¿Se ha pulsado en este fotograma, con el teclado o con el mando?
    public static bool Pulsado(Accion accion)
    {
        Asignacion a = Tabla[accion];
        Keyboard teclado = Keyboard.current;
        if (teclado != null)
        {
            foreach (Key tecla in a.Teclas)
            {
                if (teclado[tecla].wasPressedThisFrame) return true;
            }
        }
        Gamepad mando = Gamepad.current;
        return mando != null && a.Boton != null && a.Boton(mando).wasPressedThisFrame;
    }

    // Los iconos de esa acción en el dispositivo de ahora (el zoom con mando son dos: LT y RT)
    public static List<Sprite> Iconos(Accion accion)
    {
        Asignacion a = Tabla[accion];
        string nombres = Actual == Dispositivo.Xbox ? a.Xbox : Actual == Dispositivo.PlayStation ? a.PlayStation : a.Teclado;
        if (string.IsNullOrEmpty(nombres)) nombres = a.Teclado;   // sin botón de mando: se enseña la tecla

        List<Sprite> iconos = new List<Sprite>();
        foreach (string nombre in nombres.Split(' '))
        {
            Sprite sprite = Cargar(nombre);
            if (sprite != null) iconos.Add(sprite);
        }
        return iconos;
    }

    private static Sprite Cargar(string nombre)
    {
        if (Sprites.TryGetValue(nombre, out Sprite sprite)) return sprite;
        sprite = Resources.Load<Sprite>(Carpeta + nombre);
        if (sprite == null)
        {
            // Por si se importó como textura normal y no como sprite (ver ImportarIconosControles)
            Texture2D textura = Resources.Load<Texture2D>(Carpeta + nombre);
            if (textura != null) sprite = Sprite.Create(textura, new Rect(0, 0, textura.width, textura.height), new Vector2(0.5f, 0.5f), 100f);
        }
        if (sprite == null) Debug.LogWarning("Controles: falta el icono Resources/" + Carpeta + nombre + ".png");
        Sprites[nombre] = sprite;
        return sprite;
    }

    private static void Poner(Dispositivo dispositivo)
    {
        if (dispositivo == Actual) return;
        Actual = dispositivo;
        Cambiado?.Invoke();
    }

    // Mira cada fotograma qué se ha tocado
    private class Vigilante : MonoBehaviour
    {
        private void Update()
        {
            Gamepad mando = Gamepad.current;
            if (mando != null && Tocado(mando))
            {
                Poner(mando is DualShockGamepad ? Dispositivo.PlayStation : Dispositivo.Xbox);
                return;
            }

            Keyboard teclado = Keyboard.current;
            Mouse raton = Mouse.current;
            bool tecla = teclado != null && teclado.anyKey.wasPressedThisFrame;
            bool clic = raton != null && (raton.leftButton.wasPressedThisFrame || raton.rightButton.wasPressedThisFrame ||
                                          raton.scroll.ReadValue().sqrMagnitude > 0.01f || raton.delta.ReadValue().sqrMagnitude > 25f);
            if (tecla || clic) Poner(Dispositivo.Teclado);
        }

        // Un botón o un stick de verdad: los mandos mandan datos aunque nadie los toque
        private static bool Tocado(Gamepad m)
        {
            return m.buttonSouth.wasPressedThisFrame || m.buttonEast.wasPressedThisFrame || m.buttonWest.wasPressedThisFrame ||
                   m.buttonNorth.wasPressedThisFrame || m.leftShoulder.wasPressedThisFrame || m.rightShoulder.wasPressedThisFrame ||
                   m.startButton.wasPressedThisFrame || m.selectButton.wasPressedThisFrame ||
                   m.dpad.up.wasPressedThisFrame || m.dpad.down.wasPressedThisFrame || m.dpad.left.wasPressedThisFrame || m.dpad.right.wasPressedThisFrame ||
                   m.leftTrigger.ReadValue() > 0.5f || m.rightTrigger.ReadValue() > 0.5f ||
                   m.leftStick.ReadValue().sqrMagnitude > 0.25f || m.rightStick.ReadValue().sqrMagnitude > 0.25f;
        }
    }
}
