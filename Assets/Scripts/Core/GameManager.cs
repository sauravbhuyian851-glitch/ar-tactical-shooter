using System;
using UnityEngine;

namespace ARShooter.Core
{
    public enum MatchMode { Solo, FreeForAll, Teams, Practice }

    /// <summary>
    /// Central match controller with Light Wars 500 HP baseline, Solo Wave tracking,
    /// Squad FFA / 3v3 Teams / Practice support, and kill feed events.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Match Settings")]
        [SerializeField] private float squadDurationSeconds = 180f;
        [SerializeField] private int maxHealth = 500;

        public int CurrentHealth { get; private set; }
        public int MaxHealth => maxHealth;
        public float RemainingTime { get; private set; }
        public int Eliminations { get; private set; }
        public int Headshots { get; private set; }
        public int CurrentWave { get; private set; } = 1;
        public bool IsPaused { get; private set; }
        public bool IsMatchActive { get; private set; }
        public MatchMode ActiveMode { get; private set; } = MatchMode.Solo;
        public bool IsSoloMode => ActiveMode == MatchMode.Solo;

        public event Action<int, int> OnHealthChanged;
        public event Action<float> OnTimerUpdated;
        public event Action<int> OnEliminationScored;
        public event Action<int> OnWaveChanged;
        public event Action<string> OnFeedBanner;
        public event Action<bool> OnPauseChanged;
        public event Action OnMatchStarted;
        public event Action OnPlayerDamaged;
        public event Action OnPlayerEliminated;
        public event Action OnMatchEnded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            IsMatchActive = false;
            CurrentHealth = maxHealth;
            RemainingTime = squadDurationSeconds;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnTimerUpdated?.Invoke(RemainingTime);
        }

        private void Update()
        {
            if (!IsMatchActive || IsPaused) return;

            if (ActiveMode == MatchMode.Solo || ActiveMode == MatchMode.Practice)
            {
                // Solo/Practice has no countdown clock (wave survival)
                return;
            }

            RemainingTime -= Time.deltaTime;
            if (RemainingTime <= 0f)
            {
                RemainingTime = 0f;
                IsMatchActive = false;
                OnTimerUpdated?.Invoke(RemainingTime);
                ProgressionManager.Instance?.RecordMatchFinish(Eliminations > 0, 0);
                OnMatchEnded?.Invoke();
                return;
            }

            OnTimerUpdated?.Invoke(RemainingTime);
        }

        public void StartMatch(MatchMode mode)
        {
            ActiveMode = mode;
            CurrentHealth = maxHealth;
            RemainingTime = squadDurationSeconds;
            Eliminations = 0;
            Headshots = 0;
            CurrentWave = 1;
            IsPaused = false;
            IsMatchActive = true;
            Time.timeScale = 1f;

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnTimerUpdated?.Invoke(RemainingTime);
            OnEliminationScored?.Invoke(Eliminations);
            OnWaveChanged?.Invoke(CurrentWave);
            OnPauseChanged?.Invoke(false);
            OnMatchStarted?.Invoke();
        }

        public void SetWave(int wave)
        {
            CurrentWave = wave;
            OnWaveChanged?.Invoke(CurrentWave);
        }

        public void PostFeed(string text)
        {
            OnFeedBanner?.Invoke(text);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = IsPaused ? 0f : 1f;
            OnPauseChanged?.Invoke(IsPaused);
        }

        public void TogglePause()
        {
            if (!IsMatchActive) return;
            SetPaused(!IsPaused);
        }

        public void StopToLobby()
        {
            IsMatchActive = false;
            IsPaused = false;
            Time.timeScale = 1f;
            OnPauseChanged?.Invoke(false);
        }

        public void AddHealth(int amount)
        {
            if (!IsMatchActive) return;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        public void ApplyDamage(int amount)
        {
            if (!IsMatchActive || CurrentHealth <= 0) return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnPlayerDamaged?.Invoke();

            if (CurrentHealth == 0)
            {
                IsMatchActive = false;
                ProgressionManager.Instance?.RecordMatchFinish(false, IsSoloMode ? CurrentWave : 0);
                OnPlayerEliminated?.Invoke();
            }
        }

        public void RegisterElimination()
        {
            Eliminations++;
            OnEliminationScored?.Invoke(Eliminations);
        }

        public void RegisterHeadshot()
        {
            Headshots++;
        }
    }
}
