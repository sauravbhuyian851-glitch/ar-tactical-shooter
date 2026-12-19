using System;
using UnityEngine;

namespace ARShooter.Core
{
    /// <summary>
    /// Central match state controller managing health, match timer, pause state, kills, and headshots.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Match Settings")]
        [SerializeField] private float matchDurationSeconds = 120f;
        [SerializeField] private int maxHealth = 100;

        public int CurrentHealth { get; private set; }
        public int MaxHealth => maxHealth;
        public float RemainingTime { get; private set; }
        public int Eliminations { get; private set; }
        public int Headshots { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsMatchActive { get; private set; }

        public event Action<int, int> OnHealthChanged;
        public event Action<float> OnTimerUpdated;
        public event Action<int> OnEliminationScored;
        public event Action<bool> OnPauseChanged;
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
            // Wait in Lobby until player selects Solo or PvP
            IsMatchActive = false;
            CurrentHealth = maxHealth;
            RemainingTime = matchDurationSeconds;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnTimerUpdated?.Invoke(RemainingTime);
        }

        private void Update()
        {
            if (!IsMatchActive || IsPaused) return;

            RemainingTime -= Time.deltaTime;
            if (RemainingTime <= 0f)
            {
                RemainingTime = 0f;
                IsMatchActive = false;
                OnTimerUpdated?.Invoke(RemainingTime);
                OnMatchEnded?.Invoke();
                return;
            }

            OnTimerUpdated?.Invoke(RemainingTime);
        }

        public void StartMatch()
        {
            CurrentHealth = maxHealth;
            RemainingTime = matchDurationSeconds;
            Eliminations = 0;
            Headshots = 0;
            IsPaused = false;
            IsMatchActive = true;
            Time.timeScale = 1f;

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnTimerUpdated?.Invoke(RemainingTime);
            OnEliminationScored?.Invoke(Eliminations);
            OnPauseChanged?.Invoke(false);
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

        public void ApplyDamage(int amount)
        {
            if (!IsMatchActive || CurrentHealth <= 0) return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnPlayerDamaged?.Invoke();

            if (CurrentHealth == 0)
            {
                IsMatchActive = false;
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
