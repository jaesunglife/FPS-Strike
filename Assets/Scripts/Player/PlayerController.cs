using UnityEngine;

namespace MobileFPS
{
    /// <summary>First-person movement: walk / sprint / crouch / jump, look with recoil.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public Camera Cam { get; private set; }
        public Transform CamPivot { get; private set; }
        public Health Health { get; private set; }
        public PlayerHealth PlayerHealth { get; private set; }
        public WeaponManager Weapons { get; private set; }

        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsGrounded { get; private set; }
        /// <summary>0 = still, 1 = walking, more when sprinting. Used for spread and weapon bob.</summary>
        public float MoveAmount { get; private set; }
        public float Yaw => yaw;

        /// <summary>Look sensitivity multiplier (lowered while aiming down sights).</summary>
        public float LookScale = 1f;

        public float walkSpeed = 4.5f;
        public float sprintSpeed = 7.2f;
        public float crouchSpeed = 2.2f;
        public float jumpHeight = 1.1f;
        public float gravity = -22f;
        public float standHeight = 1.8f;
        public float crouchHeight = 1.1f;

        CharacterController cc;
        float yaw, pitch, verticalVel;
        Vector2 recoil;
        Vector3 spawnPos;
        float spawnYaw;

        public static PlayerController Create(Vector3 position, float yaw, Transform parent)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.4f;
            cc.skinWidth = 0.04f;
            cc.slopeLimit = 50f;

            var health = go.AddComponent<Health>();
            health.Init(100f);
            go.AddComponent<PlayerHealth>();

            var pc = go.AddComponent<PlayerController>();
            pc.spawnPos = position;
            pc.spawnYaw = yaw;
            pc.yaw = yaw;
            return pc;
        }

        void Awake()
        {
            Instance = this;
            cc = GetComponent<CharacterController>();
            Health = GetComponent<Health>();
            PlayerHealth = GetComponent<PlayerHealth>();

            CamPivot = new GameObject("CameraPivot").transform;
            CamPivot.SetParent(transform, false);
            CamPivot.localPosition = new Vector3(0, standHeight - 0.15f, 0);

            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(CamPivot, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.fieldOfView = 70f;
            Cam.nearClipPlane = 0.03f;
            Cam.farClipPlane = 250f;
            camGo.AddComponent<AudioListener>();

            Weapons = gameObject.AddComponent<WeaponManager>();
            Weapons.Init(this);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Kick the view. Part of the kick is permanent, the rest recovers.</summary>
        public void AddRecoil(float up, float side)
        {
            pitch -= up * 0.35f;
            yaw += side * 0.35f;
            recoil += new Vector2(up * 0.65f, side * 0.65f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.Instance;
            var input = MobileInput.Instance;
            bool active = gm != null && gm.IsPlaying && !Health.IsDead && input != null;

            Vector2 move = Vector2.zero;
            if (active)
            {
                Vector2 look = input.Look * LookScale;
                yaw += look.x;
                pitch -= look.y * (Settings.InvertY ? -1f : 1f);
                pitch = Mathf.Clamp(pitch, -85f, 85f);
                move = Vector2.ClampMagnitude(input.Move, 1f);

                if (input.CrouchPressed) SetCrouch(!IsCrouching);
                if (input.JumpPressed)
                {
                    if (IsCrouching) SetCrouch(false);
                    else if (IsGrounded) verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }

            recoil = Vector2.Lerp(recoil, Vector2.zero, 1f - Mathf.Exp(-9f * dt));
            transform.rotation = Quaternion.Euler(0, yaw + recoil.y, 0);
            CamPivot.localRotation = Quaternion.Euler(pitch - recoil.x, 0, 0);

            // Smooth crouch
            float targetH = IsCrouching ? crouchHeight : standHeight;
            float h = Mathf.MoveTowards(cc.height, targetH, dt * 5f);
            cc.height = h;
            cc.center = new Vector3(0, h * 0.5f, 0);
            CamPivot.localPosition = new Vector3(0, h - 0.15f, 0);

            IsSprinting = active && input.SprintHeld && move.y > 0.5f && !IsCrouching && Weapons.AimBlend < 0.5f;
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            if (Weapons.AimBlend > 0.5f) speed *= 0.6f;

            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
            if (IsGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += gravity * dt;

            CollisionFlags flags = cc.Move((wish + Vector3.up * verticalVel) * dt);
            IsGrounded = (flags & CollisionFlags.Below) != 0 || cc.isGrounded;
            if ((flags & CollisionFlags.Above) != 0 && verticalVel > 0f) verticalVel = 0f;

            MoveAmount = IsGrounded ? move.magnitude * (speed / walkSpeed) : 0f;

            if (transform.position.y < -20f) Teleport(spawnPos, spawnYaw);
        }

        void SetCrouch(bool crouch)
        {
            if (!crouch && IsCrouching)
            {
                // Don't stand up into a ceiling.
                Vector3 origin = transform.position + Vector3.up * (crouchHeight - 0.1f);
                if (Physics.Raycast(origin, Vector3.up, standHeight - crouchHeight + 0.1f, ~0,
                        QueryTriggerInteraction.Ignore))
                    return;
            }
            IsCrouching = crouch;
        }

        public void Teleport(Vector3 pos, float newYaw)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            yaw = newYaw;
            pitch = 0f;
            verticalVel = 0f;
        }
    }
}
