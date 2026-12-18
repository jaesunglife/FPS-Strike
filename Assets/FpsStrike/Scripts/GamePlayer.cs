using UnityEngine;

namespace FpsStrike
{
    /// <summary>플레이어 이동, 점프, 앉기, 시점, 피격.</summary>
    public partial class Game
    {
        // 위치(발 기준), 속도, 시점. yaw 0 = +Z 방향, pitch 양수 = 위를 봄
        public float px, py, pz, vx, vy, vz, yaw, pitch;
        public bool onGround = true, crouch;
        public float hp = 100, eye = 1.65f;
        const float PR = 0.4f;
        bool sprinting;
        float hSpeed, bob, stepT, hurtT, shake;

        void ResetPlayer()
        {
            px = 0; py = 0; pz = 36; vx = vy = vz = 0; yaw = Mathf.PI; pitch = 0;
            onGround = true; hp = 100; crouch = false; eye = 1.65f; shake = 0; hurtT = 0;
            ResetWeapons();
        }

        float ChestY => py + (crouch ? 0.85f : 1.2f);
        float EyeY => py + eye;

        void UpdatePlayer()
        {
            // 시점
            if (ignoreLookT > 0) { ignoreLookT -= dt; Controls.Look = Vector2.zero; }
            var look = Controls.Look;
            if (Mathf.Abs(look.x) > 400 || Mathf.Abs(look.y) > 400) look = Vector2.zero; // 커서 잠금 직후 튀는 값 무시
            float fovK = cam.fieldOfView / 75f;
            float k = 0.0022f * sens * fovK;
            yaw += look.x * k;
            pitch += look.y * k;
            yaw += Controls.PadLook.x * 2.6f * sens * fovK * dt;
            pitch += Controls.PadLook.y * 1.8f * sens * fovK * dt;
            pitch = Mathf.Clamp(pitch, -1.5f, 1.5f);

            if (Controls.Crouch) crouch = !crouch;

            // 이동
            var mv = Controls.Move;
            sprinting = Controls.Sprint && mv.y > 0.3f && !crouch && ads < 0.3f;
            float speed = crouch ? 2.6f : sprinting ? 8f : 5.4f;
            speed *= Mathf.Lerp(1f, 0.55f, ads);
            float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw);
            float wx = mv.x * c + mv.y * s, wz = -mv.x * s + mv.y * c;
            float accel = onGround ? 14f : 3f;
            float a = Mathf.Min(1, accel * dt);
            vx = Mathf.Lerp(vx, wx * speed, a);
            vz = Mathf.Lerp(vz, wz * speed, a);
            if (Controls.Jump && onGround) { vy = 7.6f; onGround = false; crouch = false; }
            vy -= 22f * dt;

            float height = crouch ? 1.2f : 1.8f;
            float nx = px + vx * dt, nz = pz + vz * dt;
            PushOut(ref nx, ref nz, PR, py, height, 0.45f);
            px = nx; pz = nz;

            float ny = py + vy * dt;
            float gy = GroundAt(px, pz, PR * 0.85f, py, 0.45f);
            if (vy > 0)
            {
                foreach (var b in boxes)
                    if (b.y0 >= py + height - 0.05f && ny + height > b.y0 && CircleBox(px, pz, PR * 0.85f, b)) { ny = b.y0 - height; vy = 0; }
            }
            if (ny <= gy)
            {
                if (!onGround && vy < -6) { shake = Mathf.Min(0.5f, shake + 0.15f); Sound.Play("step", 0.6f); }
                ny = gy; vy = 0; onGround = true;
            }
            else if (ny > gy + 0.05f) onGround = false;
            py = ny;

            eye = Mathf.Lerp(eye, crouch ? 1.05f : 1.65f, Mathf.Min(1, dt * 12));
            hSpeed = Mathf.Sqrt(vx * vx + vz * vz);
            if (onGround && hSpeed > 0.8f)
            {
                bob += dt * hSpeed * 1.7f;
                stepT -= dt * hSpeed;
                if (stepT <= 0) { stepT = sprinting ? 3.4f : 3f; Sound.Play("step", 0.25f); }
            }
        }

        void UpdateCamera()
        {
            shake = Mathf.Max(0, shake - dt * 2.2f);
            float sx = (Random.value - 0.5f) * shake * 0.05f, sy = (Random.value - 0.5f) * shake * 0.05f;
            float bobY = state == St.Play ? Mathf.Abs(Mathf.Sin(bob * 0.5f)) * 0.04f * Mathf.Min(1, hSpeed / 5f) : 0;
            camT.position = new Vector3(px, py + eye + bobY, pz);
            float roll = state == St.Over ? 24f : 0f;
            camT.rotation = Quaternion.Euler(-(pitch + recoilP + sy) * Mathf.Rad2Deg, (yaw + recoilY + sx) * Mathf.Rad2Deg, roll);
            vmCam.enabled = state == St.Play || state == St.Pause;
            if (flashLight != null) flashLight.transform.position = camT.position;
        }

        void DamagePlayer(float d, float sx, float sz)
        {
            if (state != St.Play || god) return;
            hp = Mathf.Max(0, hp - d);
            hurtT = 0.35f;
            shake = Mathf.Min(0.6f, shake + d * 0.012f);
            Sound.Play("hurt", 0.8f);
            float ang = Mathf.Atan2(sx - px, sz - pz) - yaw;
            dmgIndicators.Add(new Vector2(ang, 1.1f));
            if (hp <= 0) GameOver();
        }

        /// <summary>화면 기준 좌우 위치(-1 왼쪽 .. 1 오른쪽). 효과음 좌우 소리에 씁니다.</summary>
        float RelPan(float x, float z)
        {
            float dx = x - px, dz = z - pz, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 0.01f) return 0;
            float rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw);
            return (dx * rx + dz * rz) / d;
        }
    }
}
