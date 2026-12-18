using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MobileFPS
{
    public enum EnemyType
    {
        Grunt,  // balanced rifleman, strafes while shooting
        Rusher, // fast, closes distance, short range
        Heavy   // slow, tanky, long bursts
    }

    /// <summary>
    /// NavMesh soldier: hunts around the player's area, chases on sight, attacks in range,
    /// reacts to being shot, and dies (falls over).
    /// </summary>
    public class EnemyAI : MonoBehaviour
    {
        public static readonly List<EnemyAI> All = new List<EnemyAI>();

        enum State { Hunt, Chase, Attack, Dead }

        public EnemyType Type { get; private set; }
        public int ScoreValue { get; private set; }
        public bool IsDead => state == State.Dead;

        NavMeshAgent agent;
        Health health;
        Transform eye, muzzle;
        Renderer[] renderers;
        Material[] materials;
        Color[] baseColors;
        State state = State.Hunt;

        float speed, sightRange = 50f, attackRange, damage, accuracy, shotInterval, burstPause;
        int burstSize, burstLeft;
        float nextShot, lastSeen = -99f, repathAt, strafeAt, flashTimer;
        Vector3 lastKnown;

        public static EnemyAI Spawn(EnemyType type, Vector3 position, Transform parent, float hpScale)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            Color body, helmet = new Color(0.18f, 0.18f, 0.2f);
            float s, hp;
            switch (type)
            {
                case EnemyType.Rusher:
                    body = new Color(0.85f, 0.45f, 0.1f); s = 0.9f; hp = 70f;
                    break;
                case EnemyType.Heavy:
                    body = new Color(0.22f, 0.22f, 0.28f); s = 1.2f; hp = 280f;
                    helmet = new Color(0.5f, 0.1f, 0.1f);
                    break;
                default:
                    body = new Color(0.55f, 0.18f, 0.15f); s = 1f; hp = 100f;
                    break;
            }

            var health = go.AddComponent<Health>();
            health.Init(hp * hpScale);

            // Body + head hitboxes
            var bodyGo = WorldFactory.Prim(PrimitiveType.Capsule, "Body", go.transform, new Vector3(0, 0.9f * s, 0),
                new Vector3(0.75f, 0.9f, 0.75f) * s, body, true);
            bodyGo.AddComponent<HitBox>().Owner = health;

            var head = WorldFactory.Prim(PrimitiveType.Sphere, "Head", go.transform, new Vector3(0, 1.92f * s, 0),
                Vector3.one * 0.42f * s, helmet, true);
            var headBox = head.AddComponent<HitBox>();
            headBox.Owner = health;
            headBox.IsHead = true;

            WorldFactory.Prim(PrimitiveType.Cube, "Visor", go.transform, new Vector3(0, 1.94f * s, 0.17f * s),
                new Vector3(0.3f, 0.08f, 0.1f) * s, new Color(0.2f, 0.9f, 1f), false);
            WorldFactory.Prim(PrimitiveType.Cube, "Gun", go.transform, new Vector3(0.25f * s, 1.2f * s, 0.45f * s),
                new Vector3(0.08f, 0.1f, 0.6f) * s, new Color(0.1f, 0.1f, 0.1f), false);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = new Vector3(0.25f * s, 1.22f * s, 0.8f * s);
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0, 1.9f * s, 0);

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f * s;
            agent.height = 1.9f * s;
            agent.angularSpeed = 540f;
            agent.acceleration = 16f;
            agent.Warp(position);

            var ai = go.AddComponent<EnemyAI>();
            ai.Setup(type, agent, health, eye, muzzle);
            return ai;
        }

        void Setup(EnemyType type, NavMeshAgent navAgent, Health hp, Transform eyeT, Transform muzzleT)
        {
            Type = type;
            agent = navAgent;
            health = hp;
            eye = eyeT;
            muzzle = muzzleT;

            switch (type)
            {
                case EnemyType.Rusher:
                    speed = 6f; attackRange = 10f; damage = 9f; accuracy = 0.7f;
                    burstSize = 1; shotInterval = 0.7f; burstPause = 0.7f; ScoreValue = 120;
                    agent.stoppingDistance = 2.5f;
                    break;
                case EnemyType.Heavy:
                    speed = 2.4f; attackRange = 30f; damage = 4f; accuracy = 0.35f;
                    burstSize = 8; shotInterval = 0.1f; burstPause = 1.6f; ScoreValue = 250;
                    agent.stoppingDistance = 1f;
                    break;
                default:
                    speed = 3.5f; attackRange = 25f; damage = 7f; accuracy = 0.55f;
                    burstSize = 3; shotInterval = 0.15f; burstPause = 1.2f; ScoreValue = 100;
                    agent.stoppingDistance = 1f;
                    break;
            }
            agent.speed = speed;
            burstLeft = burstSize;

            // Per-enemy material copies so we can flash them when hit.
            renderers = GetComponentsInChildren<Renderer>();
            materials = new Material[renderers.Length];
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                materials[i] = new Material(renderers[i].sharedMaterial);
                renderers[i].sharedMaterial = materials[i];
                baseColors[i] = materials[i].color;
            }

            health.Damaged += OnDamaged;
            health.Died += OnDied;

            // Wave enemies roughly know where the player is.
            var pc = PlayerController.Instance;
            if (pc != null)
            {
                lastKnown = RandomPointNear(pc.transform.position, 10f);
                SetDestination(lastKnown);
                repathAt = Time.time + 6f;
            }
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnDestroy()
        {
            if (materials != null)
                foreach (var m in materials)
                    if (m != null) Destroy(m);
        }

        void Update()
        {
            if (state == State.Dead) return;
            float dt = Time.deltaTime;

            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                SetFlash(Mathf.Clamp01(flashTimer / 0.12f));
            }

            var gm = GameManager.Instance;
            var pc = PlayerController.Instance;
            bool playing = gm != null && gm.IsPlaying && pc != null && !pc.Health.IsDead;
            if (!agent.isOnNavMesh) return;
            agent.isStopped = !playing;
            if (!playing) return;

            Vector3 target = pc.Cam.transform.position;
            float dist = Vector3.Distance(eye.position, target);
            bool sees = CanSee(pc, target, dist);
            if (sees)
            {
                lastSeen = Time.time;
                lastKnown = pc.transform.position;
            }

            switch (state)
            {
                case State.Hunt:
                    agent.speed = speed * 0.7f;
                    if (sees)
                    {
                        state = State.Chase;
                        break;
                    }
                    if (Time.time >= repathAt || (!agent.pathPending && agent.remainingDistance < 1.5f))
                    {
                        repathAt = Time.time + 6f;
                        SetDestination(RandomPointNear(pc.transform.position, 14f));
                    }
                    break;

                case State.Chase:
                    agent.speed = speed;
                    if (sees && dist <= attackRange)
                    {
                        state = State.Attack;
                        burstLeft = burstSize;
                        nextShot = Time.time + Random.Range(0.3f, 0.7f); // reaction time
                        break;
                    }
                    if (Time.time >= repathAt)
                    {
                        repathAt = Time.time + 0.3f;
                        SetDestination(lastKnown);
                    }
                    if (!sees && Time.time - lastSeen > 6f)
                    {
                        state = State.Hunt;
                        repathAt = 0f;
                    }
                    break;

                case State.Attack:
                    if ((!sees && Time.time - lastSeen > 1f) || dist > attackRange * 1.2f)
                    {
                        state = State.Chase;
                        repathAt = 0f;
                        break;
                    }
                    FaceTowards(target, dt);
                    if (Type == EnemyType.Rusher)
                    {
                        agent.speed = speed;
                        if (Time.time >= repathAt)
                        {
                            repathAt = Time.time + 0.25f;
                            SetDestination(pc.transform.position);
                        }
                    }
                    else
                    {
                        agent.speed = speed * 0.5f;
                        if (Time.time >= strafeAt)
                        {
                            strafeAt = Time.time + Random.Range(1.5f, 3f);
                            Vector3 side = transform.right * (Random.value < 0.5f ? -1f : 1f) * Random.Range(2f, 4f);
                            SetDestination(RandomPointNear(transform.position + side, 1.5f));
                        }
                    }
                    if (sees && Time.time >= nextShot) Shoot(pc, target, dist);
                    break;
            }

            agent.updateRotation = state != State.Attack;
        }

        bool CanSee(PlayerController pc, Vector3 target, float dist)
        {
            float range = pc.IsCrouching ? sightRange * 0.75f : sightRange;
            if (dist > range) return false;
            Vector3 dir = target - eye.position;
            // Outside a 150 degree view cone, unless alert or very close (can "hear" the player)
            bool alert = Time.time - lastSeen < 3f;
            if (!alert && dist > 6f && Vector3.Angle(transform.forward, dir) > 75f) return false;
            if (!Combat.Raycast(eye.position, dir.normalized, dist + 0.5f, transform, out var hit)) return false;
            return hit.collider.transform.IsChildOf(pc.transform);
        }

        void Shoot(PlayerController pc, Vector3 target, float dist)
        {
            Vector3 origin = muzzle.position;
            float hitChance = accuracy * Mathf.Lerp(1f, 0.35f, dist / (attackRange * 1.3f));
            if (pc.IsCrouching) hitChance *= 0.8f;
            if (pc.MoveAmount > 0.6f) hitChance *= 0.75f;

            Vector3 aim = target + Vector3.down * 0.35f;
            if (Random.value >= hitChance) aim += Random.onUnitSphere * Random.Range(0.8f, 1.8f);
            Vector3 dir = (aim - origin).normalized;

            Vector3 end = origin + dir * 80f;
            if (Combat.Raycast(origin, dir, 80f, transform, out var hit))
            {
                end = hit.point;
                if (hit.collider.transform.IsChildOf(pc.transform))
                    pc.Health.TakeDamage(damage, transform.position);
                else
                    Effects.Impact(hit.point, hit.normal, false);
            }

            Effects.Tracer(origin, end, new Color(1f, 0.55f, 0.2f));
            Effects.Flash(origin, 0.18f);
            SoundFx.PlayAt(SoundFx.EnemyShot, origin, 0.7f);

            burstLeft--;
            if (burstLeft <= 0)
            {
                burstLeft = burstSize;
                nextShot = Time.time + burstPause * Random.Range(0.8f, 1.2f);
            }
            else
            {
                nextShot = Time.time + shotInterval;
            }
        }

        void FaceTowards(Vector3 target, float dt)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 540f * dt);
        }

        void SetDestination(Vector3 p)
        {
            if (agent != null && agent.isOnNavMesh) agent.SetDestination(p);
        }

        static Vector3 RandomPointNear(Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                if (NavMesh.SamplePosition(center + new Vector3(r.x, 0, r.y), out var hit, 4f, NavMesh.AllAreas))
                    return hit.position;
            }
            return center;
        }

        void SetFlash(float amount)
        {
            if (materials == null) return;
            for (int i = 0; i < materials.Length; i++)
                materials[i].color = Color.Lerp(baseColors[i], Color.white, amount);
        }

        void OnDamaged(float amount, Vector3 source)
        {
            flashTimer = 0.12f;
            if (state == State.Hunt || state == State.Chase)
            {
                var pc = PlayerController.Instance;
                if (pc != null) lastKnown = pc.transform.position;
                lastSeen = Time.time;
                state = State.Chase;
                repathAt = 0f;
            }
        }

        void OnDied()
        {
            state = State.Dead;
            All.Remove(this);
            SetFlash(0f);
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (WaveManager.Instance != null) WaveManager.Instance.OnEnemyDied(this);
            StartCoroutine(FallOver());
            Destroy(gameObject, 3.5f);
        }

        IEnumerator FallOver()
        {
            Quaternion start = transform.rotation;
            Quaternion end = start * Quaternion.Euler(-85f, 0f, 0f);
            Vector3 p0 = transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                transform.rotation = Quaternion.Slerp(start, end, t * t);
                transform.position = p0 + Vector3.up * (0.2f * t);
                yield return null;
            }
            transform.rotation = end;
        }
    }
}
