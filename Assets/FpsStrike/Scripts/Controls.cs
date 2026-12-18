using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FpsStrike
{
    /// <summary>
    /// 키보드+마우스, 게임패드 입력을 한곳에서 읽습니다.
    /// 새 Input System이 켜져 있으면 그것을, 아니면 기존 Input Manager를 씁니다.
    /// </summary>
    public static class Controls
    {
        public static Vector2 Move;      // x: 오른쪽, y: 앞
        public static Vector2 Look;      // 마우스 이동량(픽셀 단위에 가깝게)
        public static Vector2 PadLook;   // 오른쪽 스틱(-1..1)
        public static bool Fire, Ads, Sprint;
        public static bool Jump, Reload, Grenade, Crouch, NextWeapon, PrevWeapon, Pause, Click, Confirm;
        public static int WeaponSlot;    // 0 = 없음, 1..3

        public static void Read()
        {
            Move = Look = PadLook = Vector2.zero;
            Fire = Ads = Sprint = false;
            Jump = Reload = Grenade = Crouch = NextWeapon = PrevWeapon = Pause = Click = Confirm = false;
            WeaponSlot = 0;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) Move.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) Move.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) Move.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) Move.x -= 1;
                Sprint |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                Jump |= kb.spaceKey.wasPressedThisFrame;
                Reload |= kb.rKey.wasPressedThisFrame;
                Grenade |= kb.gKey.wasPressedThisFrame;
                Crouch |= kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;
                NextWeapon |= kb.qKey.wasPressedThisFrame;
                Pause |= kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) WeaponSlot = 1;
                if (kb.digit2Key.wasPressedThisFrame) WeaponSlot = 2;
                if (kb.digit3Key.wasPressedThisFrame) WeaponSlot = 3;
                Confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            }
            var ms = Mouse.current;
            if (ms != null)
            {
                Look += ms.delta.ReadValue();
                Fire |= ms.leftButton.isPressed;
                Ads |= ms.rightButton.isPressed;
                Click |= ms.leftButton.wasPressedThisFrame;
                float sc = ms.scroll.ReadValue().y;
                if (sc < 0) NextWeapon = true; else if (sc > 0) PrevWeapon = true;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                Move += gp.leftStick.ReadValue();
                PadLook = gp.rightStick.ReadValue();
                Fire |= gp.rightTrigger.ReadValue() > 0.4f;
                Ads |= gp.leftTrigger.ReadValue() > 0.4f;
                Sprint |= gp.leftStickButton.isPressed;
                Jump |= gp.buttonSouth.wasPressedThisFrame;
                Crouch |= gp.buttonEast.wasPressedThisFrame;
                Reload |= gp.buttonWest.wasPressedThisFrame;
                NextWeapon |= gp.buttonNorth.wasPressedThisFrame;
                Grenade |= gp.rightShoulder.wasPressedThisFrame;
                Pause |= gp.startButton.wasPressedThisFrame;
                Confirm |= gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame;
            }
#else
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) Move.y += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) Move.y -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) Move.x += 1;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) Move.x -= 1;
            Sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            Jump = Input.GetKeyDown(KeyCode.Space);
            Reload = Input.GetKeyDown(KeyCode.R);
            Grenade = Input.GetKeyDown(KeyCode.G);
            Crouch = Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl);
            NextWeapon = Input.GetKeyDown(KeyCode.Q);
            Pause = Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
            if (Input.GetKeyDown(KeyCode.Alpha1)) WeaponSlot = 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) WeaponSlot = 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) WeaponSlot = 3;
            // 기존 Input Manager의 Mouse X/Y는 (이동 픽셀 x 0.1) 이므로 10배 해서 픽셀 단위로 맞춥니다.
            Look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
            Fire = Input.GetMouseButton(0);
            Ads = Input.GetMouseButton(1);
            Click = Input.GetMouseButtonDown(0);
            Confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            float sc = Input.mouseScrollDelta.y;
            if (sc < 0) NextWeapon = true; else if (sc > 0) PrevWeapon = true;
#endif
            if (Move.sqrMagnitude > 1f) Move.Normalize();
        }
    }
}
