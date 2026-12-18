using UnityEngine;

namespace MobileFPS
{
    /// <summary>
    /// Touch controls (floating joystick, drag-to-look, on-screen buttons) plus a keyboard/mouse
    /// fallback for testing in the editor. Uses the legacy Input Manager.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MobileInput : MonoBehaviour
    {
        public static MobileInput Instance { get; private set; }

        /// <summary>Set by GameManager: only true while playing.</summary>
        public bool Enabled;

        public Vector2 Move { get; private set; }
        /// <summary>Look delta in degrees for this frame (x = yaw, y = pitch).</summary>
        public Vector2 Look { get; private set; }
        public bool FireHeld { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool CrouchPressed { get; private set; }
        public bool ReloadPressed { get; private set; }
        public bool AimPressed { get; private set; }
        public bool SwitchPressed { get; private set; }
        public bool PausePressed { get; private set; }
        public bool ShowTouchControls { get; private set; }
        public string Error { get; private set; }

        const float TouchLookSpeed = 0.13f; // degrees per virtual pixel dragged
        const float MouseLookSpeed = 2.0f;
        const float JoyRadius = 80f;

        class TouchButton
        {
            public string Label;
            public Vector2 Center;
            public float Radius;
            public bool IsFire;
            public int Finger = -1;
            public bool Held;
            public bool Pressed;

            public bool Contains(Vector2 p) => (p - Center).sqrMagnitude <= Radius * Radius * 1.3f;

            public void Release()
            {
                Finger = -1;
                Held = false;
            }
        }

        readonly TouchButton fireR = new TouchButton { Label = "FIRE", IsFire = true };
        readonly TouchButton fireL = new TouchButton { Label = "FIRE", IsFire = true };
        readonly TouchButton aim = new TouchButton { Label = "AIM" };
        readonly TouchButton reload = new TouchButton { Label = "RELOAD" };
        readonly TouchButton jump = new TouchButton { Label = "JUMP" };
        readonly TouchButton crouch = new TouchButton { Label = "CROUCH" };
        readonly TouchButton swap = new TouchButton { Label = "SWAP" };
        readonly TouchButton pause = new TouchButton { Label = "II" };
        TouchButton[] buttons;

        int joyFinger = -1, lookFinger = -1;
        Vector2 joyOrigin, joyPos;
        bool forceTouchUI;

        void Awake()
        {
            Instance = this;
            buttons = new[] { fireR, fireL, aim, reload, jump, crouch, swap, pause };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Layout()
        {
            float r = UiLayout.SafeRight, l = UiLayout.SafeLeft;
            fireR.Center = new Vector2(r - 200, 520); fireR.Radius = 78;
            aim.Center = new Vector2(r - 75, 420); aim.Radius = 50;
            jump.Center = new Vector2(r - 75, 640); jump.Radius = 50;
            reload.Center = new Vector2(r - 340, 500); reload.Radius = 46;
            crouch.Center = new Vector2(r - 330, 640); crouch.Radius = 46;
            swap.Center = new Vector2(r - 200, 370); swap.Radius = 44;
            pause.Center = new Vector2(r - 50, 50); pause.Radius = 32;
            fireL.Center = new Vector2(l + 110, 330); fireL.Radius = 48;
        }

        Vector2 JoyIdleCenter => new Vector2(UiLayout.SafeLeft + 170, 560);

        void Update()
        {
            Move = Vector2.zero;
            Look = Vector2.zero;
            FireHeld = SprintHeld = false;
            JumpPressed = CrouchPressed = ReloadPressed = AimPressed = SwitchPressed = PausePressed = false;
            foreach (var b in buttons) b.Pressed = false;

#if ENABLE_LEGACY_INPUT_MANAGER
            Error = null;
            if (Input.GetKeyDown(KeyCode.F1)) forceTouchUI = !forceTouchUI;
            ShowTouchControls = forceTouchUI || Application.isMobilePlatform || Input.touchSupported;

            // Escape key, and the Android back button, toggle pause.
            if (Input.GetKeyDown(KeyCode.Escape)) PausePressed = true;

            if (!Enabled)
            {
                ReleaseAll();
                if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }

            Layout();
            ProcessTouches();

            if (joyFinger >= 0)
            {
                Vector2 d = joyPos - joyOrigin;
                if (d.magnitude > JoyRadius)
                {
                    // Floating joystick: the base follows the finger.
                    joyOrigin = joyPos - d.normalized * JoyRadius;
                    d = joyPos - joyOrigin;
                }
                Vector2 m = d / JoyRadius;
                Move = new Vector2(m.x, -m.y); // GUI y is down
                if (Move.y > 0.9f) SprintHeld = true; // push the stick all the way up to sprint
            }

            FireHeld = fireR.Held || fireL.Held;
            JumpPressed = jump.Pressed;
            CrouchPressed = crouch.Pressed;
            ReloadPressed = reload.Pressed;
            AimPressed = aim.Pressed;
            SwitchPressed = swap.Pressed;
            PausePressed |= pause.Pressed;

            if (!Application.isMobilePlatform) ProcessDesktop();
#else
            Error = "Set Project Settings > Player > Active Input Handling to 'Input Manager (Old)' or 'Both'.";
            ShowTouchControls = false;
#endif
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        void ProcessTouches()
        {
            float scale = UiLayout.Scale;
            float joyZoneRight = UiLayout.SafeLeft + (UiLayout.SafeRight - UiLayout.SafeLeft) * 0.42f;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 p = UiLayout.ScreenToVirtual(t.position);
                Vector2 delta = t.deltaPosition / scale;
                int id = t.fingerId;

                switch (t.phase)
                {
                    case TouchPhase.Began:
                        TouchButton hit = null;
                        foreach (var b in buttons)
                        {
                            if (b.Finger < 0 && b.Contains(p))
                            {
                                hit = b;
                                break;
                            }
                        }
                        if (hit != null)
                        {
                            hit.Finger = id;
                            hit.Held = true;
                            hit.Pressed = true;
                        }
                        else if (joyFinger < 0 && p.x < joyZoneRight && p.y > 180f)
                        {
                            joyFinger = id;
                            joyOrigin = p;
                            joyPos = p;
                        }
                        else if (lookFinger < 0)
                        {
                            lookFinger = id;
                        }
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (id == joyFinger) joyPos = p;
                        // Dragging on empty screen or on the right fire button both aim.
                        else if (id == lookFinger || id == fireR.Finger)
                            Look += delta * (TouchLookSpeed * Settings.Sensitivity);
                        break;

                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (id == joyFinger) joyFinger = -1;
                        if (id == lookFinger) lookFinger = -1;
                        foreach (var b in buttons)
                            if (b.Finger == id) b.Release();
                        break;
                }
            }

            if (Input.touchCount == 0) ReleaseAll();
        }

        void ProcessDesktop()
        {
            Vector2 k = Vector2.zero;
            if (Input.GetKey(KeyCode.W)) k.y += 1;
            if (Input.GetKey(KeyCode.S)) k.y -= 1;
            if (Input.GetKey(KeyCode.D)) k.x += 1;
            if (Input.GetKey(KeyCode.A)) k.x -= 1;
            if (k != Vector2.zero) Move = Vector2.ClampMagnitude(Move + k, 1f);

            if (Input.GetKey(KeyCode.LeftShift)) SprintHeld = true;
            if (Input.GetKeyDown(KeyCode.Space)) JumpPressed = true;
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl)) CrouchPressed = true;
            if (Input.GetKeyDown(KeyCode.R)) ReloadPressed = true;
            if (Input.GetKeyDown(KeyCode.Q) || Input.mouseScrollDelta.y != 0f) SwitchPressed = true;

            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (!locked)
            {
                if (Input.GetMouseButtonDown(0) && Input.touchCount == 0 && !forceTouchUI)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return;
            }

            Look += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) *
                    (MouseLookSpeed * Settings.Sensitivity);
            if (Input.GetMouseButton(0)) FireHeld = true;
            if (Input.GetMouseButtonDown(1)) AimPressed = true;
        }
#endif

        void ReleaseAll()
        {
            joyFinger = -1;
            lookFinger = -1;
            foreach (var b in buttons) b.Release();
        }

        /// <summary>Draw the touch controls. Called from HUD.OnGUI with the virtual GUI matrix applied.</summary>
        public void DrawControls()
        {
            if (!Enabled || !ShowTouchControls) return;
            Layout();

            // Joystick
            Vector2 c = joyFinger >= 0 ? joyOrigin : JoyIdleCenter;
            Vector2 k = joyFinger >= 0 ? joyPos : c;
            Vector2 off = Vector2.ClampMagnitude(k - c, JoyRadius);
            UiDraw.Circle(c, JoyRadius, new Color(1f, 1f, 1f, 0.12f));
            UiDraw.Circle(c, JoyRadius, new Color(1f, 1f, 1f, 0.35f), UiDraw.RingTex);
            UiDraw.Circle(c + off, 34f, new Color(1f, 1f, 1f, joyFinger >= 0 ? 0.6f : 0.4f));

            foreach (var b in buttons)
            {
                Color fill = b.IsFire
                    ? new Color(0.9f, 0.25f, 0.2f, b.Held ? 0.65f : 0.4f)
                    : new Color(1f, 1f, 1f, b.Held ? 0.45f : 0.18f);
                UiDraw.Circle(b.Center, b.Radius, fill);
                UiDraw.Circle(b.Center, b.Radius, new Color(1f, 1f, 1f, 0.5f), UiDraw.RingTex);
                int size = b.Radius > 60 ? 24 : 16;
                var rect = new Rect(b.Center.x - b.Radius, b.Center.y - b.Radius, b.Radius * 2, b.Radius * 2);
                UiDraw.Text(rect, b.Label, UiDraw.Style(size, TextAnchor.MiddleCenter, true), Color.white);
            }
        }
    }
}
