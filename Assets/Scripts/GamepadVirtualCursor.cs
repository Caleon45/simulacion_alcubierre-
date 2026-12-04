using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Alcubierre
{
    /// <summary>
    /// Controlador universal para mandos Xbox (XInput) y PlayStation (DualShock/DualSense).
    /// Provee movimiento autonomo con joysticks y un puntero virtual ("puntico") activable con el gatillo LT/L2
    /// para navegar cualquier menu, boton o deslizador de la simulacion sin usar raton.
    /// No depende de RigidBody.
    /// </summary>
    public class GamepadVirtualCursor : MonoBehaviour
    {
        public static GamepadVirtualCursor Instance { get; private set; }

        [Header("Ajustes de Mando")]
        public float stickDeadzone = 0.16f;
        public float cursorSpeedPxPerSec = 980f;
        public float fineCursorMultiplier = 0.48f;

        /// <summary>Indica si hay un mando Xbox o PlayStation conectado actualmente.</summary>
        public bool IsGamepadConnected => Gamepad.current != null;

        /// <summary>Indica si el modo puntero virtual ("puntico") esta activo.</summary>
        public bool IsPointerActive { get; private set; }

        /// <summary>Posicion actual del puntero virtual en coordenadas de pantalla (origen inferior-izquierdo).</summary>
        public Vector2 CursorPosition { get; private set; }

        /// <summary>Verdadero mientras el usuario mantiene pulsado el boton de clic del mando (A/X o RT/R2).</summary>
        public bool IsPointerPressed { get; private set; }

        private bool manualPointerToggleInFlight;
        private bool wasLeftTriggerPressed;
        private bool wasClickHeld;
        private bool wasInMenuState;
        private Texture2D dotTexture;
        private GUIStyle badgeStyle;
        private float scrollCooldown;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("user32.dll", CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, int dwData, UIntPtr dwExtraInfo);

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            CursorPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            BuildDotTexture();
        }

        private void OnDestroy()
        {
            ReleaseHeldClickIfNeeded();
            if (Instance == this) Instance = null;
            if (dotTexture != null) Destroy(dotTexture);
        }

        /// <summary>
        /// Sincroniza el estado de menu (en menus el puntero se activa automaticamente para navegar facilmente).
        /// </summary>
        public void SetMenuContext(bool isInMenu)
        {
            if (isInMenu != wasInMenuState)
            {
                wasInMenuState = isInMenu;
                if (isInMenu && IsGamepadConnected)
                {
                    IsPointerActive = true;
                    SyncCursorFromMouse();
                }
                else if (!isInMenu)
                {
                    IsPointerActive = manualPointerToggleInFlight;
                    ReleaseHeldClickIfNeeded();
                }
            }
        }

        public void SetPointerActive(bool active)
        {
            IsPointerActive = active;
            if (!wasInMenuState)
            {
                manualPointerToggleInFlight = active;
            }
            if (active)
            {
                SyncCursorFromMouse();
            }
            else
            {
                ReleaseHeldClickIfNeeded();
            }
        }

        public Vector2 ReadLeftStickFiltered()
        {
            return Gamepad.current != null ? ApplyDeadzone(Gamepad.current.leftStick.ReadValue()) : Vector2.zero;
        }

        public Vector2 ReadRightStickFiltered()
        {
            return Gamepad.current != null ? ApplyDeadzone(Gamepad.current.rightStick.ReadValue()) : Vector2.zero;
        }

        private Vector2 ApplyDeadzone(Vector2 raw)
        {
            float mag = raw.magnitude;
            if (mag < stickDeadzone) return Vector2.zero;
            float scaled = Mathf.Clamp01((mag - stickDeadzone) / (1f - stickDeadzone));
            return (raw / mag) * scaled;
        }

        private void SyncCursorFromMouse()
        {
            if (Mouse.current != null)
            {
                Vector2 mPos = Mouse.current.position.ReadValue();
                if (mPos.x >= 0f && mPos.x <= Screen.width && mPos.y >= 0f && mPos.y <= Screen.height)
                {
                    CursorPosition = mPos;
                    return;
                }
            }
            CursorPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        private void Update()
        {
            Gamepad gp = Gamepad.current;
            if (gp == null)
            {
                ReleaseHeldClickIfNeeded();
                IsPointerActive = false;
                return;
            }

            // 1. Gatillo izquierdo (LT / L2) activa o desactiva el puntero virtual ("puntico")
            bool ltNow = gp.leftTrigger.ReadValue() > 0.45f;
            if (ltNow && !wasLeftTriggerPressed)
            {
                SetPointerActive(!IsPointerActive);
            }
            wasLeftTriggerPressed = ltNow;

            if (!IsPointerActive)
            {
                ReleaseHeldClickIfNeeded();
                return;
            }

            // 2. Mover puntero virtual con Stick Izquierdo (rapido) o Stick Derecho (precision fina)
            Vector2 lStick = ApplyDeadzone(gp.leftStick.ReadValue());
            Vector2 rStick = ApplyDeadzone(gp.rightStick.ReadValue());
            Vector2 move = lStick + rStick * fineCursorMultiplier;

            if (move.sqrMagnitude > 0.0001f)
            {
                float dt = Time.unscaledDeltaTime;
                CursorPosition = new Vector2(
                    Mathf.Clamp(CursorPosition.x + move.x * cursorSpeedPxPerSec * dt, 2f, Mathf.Max(4f, Screen.width - 2f)),
                    Mathf.Clamp(CursorPosition.y + move.y * cursorSpeedPxPerSec * dt, 2f, Mathf.Max(4f, Screen.height - 2f))
                );

                if (Mouse.current != null)
                {
                    Mouse.current.WarpCursorPosition(CursorPosition);
                }
            }
            else if (Mouse.current != null)
            {
                // Si el usuario mueve el raton fisico mientras el puntero esta activo, sincronizar posicion
                Vector2 mPos = Mouse.current.position.ReadValue();
                if (mPos.x >= 0f && mPos.x <= Screen.width && mPos.y >= 0f && mPos.y <= Screen.height)
                {
                    CursorPosition = mPos;
                }
            }

            // 3. Clic izquierdo y arrastre de sliders con A/Cruz (buttonSouth) o Gatillo Derecho (RT/R2)
            bool clickNow = gp.buttonSouth.isPressed || gp.rightTrigger.ReadValue() > 0.45f;
            IsPointerPressed = clickNow;

            if (clickNow && !wasClickHeld)
            {
                SendOsLeftDown();
            }
            else if (!clickNow && wasClickHeld)
            {
                SendOsLeftUp();
            }
            wasClickHeld = clickNow;

            // 4. Desplazamiento vertical en listas/menus con D-Pad Arriba/Abajo
            scrollCooldown -= Time.unscaledDeltaTime;
            float dpadY = gp.dpad.ReadValue().y;
            if (Mathf.Abs(dpadY) > 0.5f && scrollCooldown <= 0f)
            {
                SendOsWheel(dpadY > 0f ? 120 : -120);
                scrollCooldown = 0.08f;
            }
        }

        private void ReleaseHeldClickIfNeeded()
        {
            if (wasClickHeld)
            {
                SendOsLeftUp();
                wasClickHeld = false;
            }
            IsPointerPressed = false;
        }

        private static void SendOsLeftDown()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero); } catch { }
#endif
        }

        private static void SendOsLeftUp()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero); } catch { }
#endif
        }

        private static void SendOsWheel(int delta)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try { mouse_event(MOUSEEVENTF_WHEEL, 0, 0, delta, UIntPtr.Zero); } catch { }
#endif
        }

        private void BuildDotTexture()
        {
            const int size = 32;
            dotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            dotTexture.filterMode = FilterMode.Bilinear;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    Color c = Color.clear;

                    if (d <= 4.5f)
                    {
                        // Nucleo central blanco brillante ("puntico")
                        c = new Color(1f, 1f, 1f, 1f);
                    }
                    else if (d <= 6.8f)
                    {
                        // Halo cian/oro de contraste
                        c = new Color(0.15f, 0.92f, 1f, 0.92f);
                    }
                    else if (d >= 11.2f && d <= 13.4f)
                    {
                        // Anillo exterior fino de punteria
                        c = new Color(0.95f, 0.72f, 0.25f, 0.85f);
                    }

                    dotTexture.SetPixel(x, y, c);
                }
            }
            dotTexture.Apply();
        }

        private void OnGUI()
        {
            if (!IsGamepadConnected) return;

            GUI.depth = -1000;

            if (badgeStyle == null)
            {
                badgeStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(8, 8, 4, 4)
                };
                badgeStyle.normal.textColor = new Color(0.88f, 0.95f, 1f, 1f);
            }

            // Indicador discreto de mando conectado y modo actual en esquina superior derecha
            string modeTxt = IsPointerActive
                ? "MANDO: PUNTERO [ON]  |  LT/L2: Vuelo  ·  A/RT: Clic  ·  Stick: Mover puntero"
                : "MANDO: MOVIMIENTO 3D  |  LT/L2: Activar Puntero  ·  Y/△: EVA  ·  X/□: Mapa 2D";

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = IsPointerActive
                ? new Color(0.92f, 0.66f, 0.18f, 0.88f)
                : new Color(0.10f, 0.34f, 0.45f, 0.82f);

            float badgeW = 470f;
            GUI.Box(new Rect(Screen.width - badgeW - 14f, 44f, badgeW, 24f), modeTxt, badgeStyle);
            GUI.backgroundColor = prevBg;

            // Dibujar el "puntico" virtual en pantalla cuando el modo puntero esta activo
            if (IsPointerActive && dotTexture != null)
            {
                float guiX = CursorPosition.x;
                float guiY = Screen.height - CursorPosition.y;
                float drawSize = IsPointerPressed ? 24f : 30f;

                Color prevCol = GUI.color;
                GUI.color = IsPointerPressed ? new Color(0.35f, 1f, 0.55f, 1f) : Color.white;
                GUI.DrawTexture(new Rect(guiX - drawSize * 0.5f, guiY - drawSize * 0.5f, drawSize, drawSize), dotTexture);
                GUI.color = prevCol;
            }
        }
    }
}
