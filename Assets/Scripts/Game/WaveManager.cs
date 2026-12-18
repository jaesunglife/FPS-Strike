using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MobileFPS
{
    /// <summary>Wave mode: spawns growing waves of enemies; clear the last wave to win.</summary>
    public class WaveManager : MonoBehaviour
    {
        public static WaveManager Instance { get; private set; }

        public int TotalWaves = 5;
        public int Wave { get; private set; }
        public int Alive { get; private set; }
        public int ToSpawn { get; private set; }
        public bool InIntermission { get; private set; }
        public float IntermissionLeft { get; private set; }
        public int EnemiesRemaining => Alive + ToSpawn;
        public Transform PickupRoot { get; private set; }

        List<Vector3> spawnPoints;
        Transform enemyRoot;
        float nextSpawn;
        bool running;

        int MaxAlive => 5 + Wave;
        int WaveSize(int wave) => 4 + wave * 2;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Init(List<Vector3> points, Transform enemies, Transform pickups)
        {
            spawnPoints = points;
            enemyRoot = enemies;
            PickupRoot = pickups;
        }

        public void Begin()
        {
            Wave = 0;
            Alive = 0;
            running = true;
            QueueNextWave();
        }

        void QueueNextWave()
        {
            Wave++;
            InIntermission = true;
            IntermissionLeft = Wave == 1 ? 3f : 6f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (!running || gm == null || !gm.IsPlaying) return;

            if (InIntermission)
            {
                IntermissionLeft -= Time.deltaTime;
                if (IntermissionLeft <= 0f)
                {
                    InIntermission = false;
                    ToSpawn = WaveSize(Wave);
                    nextSpawn = 0f;
                    if (HUD.Instance != null)
                        HUD.Instance.ShowBanner("WAVE " + Wave, Wave == TotalWaves ? "Final wave!" : "Enemies incoming", 2f);
                }
                return;
            }

            if (ToSpawn > 0 && Alive < MaxAlive && Time.time >= nextSpawn)
            {
                SpawnOne();
                nextSpawn = Time.time + 1f;
            }

            if (ToSpawn == 0 && Alive == 0) WaveCleared();
        }

        void SpawnOne()
        {
            ToSpawn--;
            Vector3 p = PickSpawnPoint();
            if (!NavMesh.SamplePosition(p, out var hit, 5f, NavMesh.AllAreas)) return;
            EnemyAI.Spawn(PickType(), hit.position, enemyRoot, 1f + 0.12f * (Wave - 1));
            Alive++;
        }

        EnemyType PickType()
        {
            float r = Random.value;
            if (Wave >= 3 && r < 0.2f) return EnemyType.Heavy;
            if (Wave >= 2 && r < 0.45f) return EnemyType.Rusher;
            return EnemyType.Grunt;
        }

        Vector3 PickSpawnPoint()
        {
            var pc = PlayerController.Instance;
            Vector3 player = pc != null ? pc.transform.position : Vector3.zero;
            Vector3 best = spawnPoints[0];
            float bestDist = -1f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = spawnPoints[Random.Range(0, spawnPoints.Count)];
                float d = Vector3.Distance(c, player);
                if (d > 25f) return c;
                if (d > bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }

        public void OnEnemyDied(EnemyAI enemy)
        {
            Alive = Mathf.Max(0, Alive - 1);
            if (GameManager.Instance != null) GameManager.Instance.AddKill(enemy.ScoreValue);

            float r = Random.value;
            Vector3 pos = enemy.transform.position;
            pos.y = Mathf.Max(0f, pos.y);
            if (r < 0.3f) Pickup.Spawn(PickupType.Ammo, pos, PickupRoot, 25f);
            else if (r < 0.45f) Pickup.Spawn(PickupType.Health, pos, PickupRoot, 25f);
        }

        void WaveCleared()
        {
            var gm = GameManager.Instance;
            int bonus = 250 * Wave;
            if (gm != null) gm.AddScore(bonus);
            var pc = PlayerController.Instance;
            if (pc != null) pc.Weapons.AddAmmo();

            if (Wave >= TotalWaves)
            {
                running = false;
                if (gm != null) gm.OnVictory();
                return;
            }
            if (HUD.Instance != null) HUD.Instance.ShowBanner("WAVE " + Wave + " CLEARED", "+" + bonus + " bonus, ammo resupplied", 3f);
            QueueNextWave();
        }
    }
}
