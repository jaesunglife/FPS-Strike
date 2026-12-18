using UnityEngine;

namespace MobileFPS
{
    public enum GameState { Menu, Playing, Paused, Victory, Defeat }

    /// <summary>Game flow: menu, playing, paused, win/lose, score.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Menu;
        public bool IsPlaying => State == GameState.Playing;
        public int Score { get; private set; }
        public int Kills { get; private set; }
        public float PlayTime { get; private set; }
        public int BestScore => PlayerPrefs.GetInt("best_score", 0);
        public bool NewBest { get; private set; }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var input = MobileInput.Instance;
            if (State == GameState.Playing)
            {
                PlayTime += Time.deltaTime;
                if (input != null && input.PausePressed) Pause();
            }
            else if (State == GameState.Paused && input != null && input.PausePressed)
            {
                Resume();
            }
        }

        public void StartGame()
        {
            Score = 0;
            Kills = 0;
            PlayTime = 0f;
            NewBest = false;
            SetState(GameState.Playing);
            if (WaveManager.Instance != null) WaveManager.Instance.Begin();
        }

        public void Pause()
        {
            if (State == GameState.Playing) SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State == GameState.Paused) SetState(GameState.Playing);
        }

        public void OnPlayerDied()
        {
            if (State != GameState.Playing) return;
            SaveBest();
            SetState(GameState.Defeat);
        }

        public void OnVictory()
        {
            if (State != GameState.Playing) return;
            SaveBest();
            SetState(GameState.Victory);
        }

        public void AddKill(int score)
        {
            Kills++;
            Score += score;
        }

        public void AddScore(int score) => Score += score;

        /// <summary>Rebuild the round. startImmediately = skip the main menu.</summary>
        public void Restart(bool startImmediately) => GameBootstrap.Restart(startImmediately);

        void SaveBest()
        {
            if (Score > BestScore)
            {
                PlayerPrefs.SetInt("best_score", Score);
                PlayerPrefs.Save();
                NewBest = true;
            }
        }

        void SetState(GameState s)
        {
            State = s;
            Time.timeScale = s == GameState.Paused ? 0f : 1f;
            if (MobileInput.Instance != null) MobileInput.Instance.Enabled = s == GameState.Playing;
        }
    }
}
