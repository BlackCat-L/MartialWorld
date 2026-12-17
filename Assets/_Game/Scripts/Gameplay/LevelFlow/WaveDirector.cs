using System;
using System.Collections.Generic;
using EdgeGap.Gameplay.AI;
using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Gameplay.LevelFlow
{
    /// <summary>
    /// Spawns simple enemy waves from scene spawn points.
    /// </summary>
    public sealed class WaveDirector : MonoBehaviour
    {
        [Serializable]
        public class WaveDef
        {
            public int count = 2;
            public float delayBefore = 1f;
        }

        [SerializeField] Transform[] spawnPoints;
        [SerializeField] GameObject enemyPrefab;
        [SerializeField] WaveDef[] waves =
        {
            new WaveDef { count = 2, delayBefore = 1.5f },
            new WaveDef { count = 3, delayBefore = 2f }
        };
        [SerializeField] Transform player;
        [SerializeField] bool autoStart = true;
        [SerializeField] float startDelay = 3f;

        readonly List<SimpleEnemyBrain> _alive = new List<SimpleEnemyBrain>();
        int _waveIndex = -1;
        float _timer;
        bool _waitingDelay;
        bool _running;
        bool _finished;

        public bool IsFinished => _finished;
        public int CurrentWave => _waveIndex + 1;
        public int AliveCount => _alive.Count;
        public event Action OnAllWavesCleared;
        public event Action<int> OnWaveStarted;

        public void Configure(Transform[] spawns, GameObject prefab, Transform playerTarget)
        {
            spawnPoints = spawns;
            enemyPrefab = prefab;
            player = playerTarget;
        }

        public void Begin()
        {
            EnsureDefaultWaves();
            _running = true;
            _finished = false;
            _waveIndex = -1;
            _waitingDelay = true;
            _timer = startDelay;
            CleanupAlive();
            Debug.Log($"[EdgeGap] WaveDirector Begin: waves={waves.Length}, spawns={(spawnPoints != null ? spawnPoints.Length : 0)}, prefab={(enemyPrefab != null ? enemyPrefab.name : "NULL")}", this);
        }

        void Awake()
        {
            EnsureDefaultWaves();
        }

        void OnEnable()
        {
            // Domain reload can clear private flags after Start(); recover here.
            if (Application.isPlaying && autoStart && !_finished && !_running)
                Begin();
        }

        void Start()
        {
            if (autoStart && !_running && !_finished)
                Begin();
        }

        void EnsureDefaultWaves()
        {
            if (waves != null && waves.Length > 0)
                return;
            waves = new[]
            {
                new WaveDef { count = 2, delayBefore = 1.5f },
                new WaveDef { count = 3, delayBefore = 2f }
            };
        }

        void Update()
        {
            if (_finished)
                return;

            if (!_running)
            {
                if (autoStart)
                    Begin();
                else
                    return;
            }

            // prune destroyed
            for (int i = _alive.Count - 1; i >= 0; i--)
            {
                if (_alive[i] == null || !_alive[i].gameObject.activeInHierarchy || _alive[i].Health.IsDead)
                    _alive.RemoveAt(i);
            }

            if (_waitingDelay)
            {
                _timer -= Time.unscaledDeltaTime;
                if (_timer > 0f)
                    return;
                _waitingDelay = false;
                StartNextWave();
                return;
            }

            if (_alive.Count == 0)
            {
                if (_waveIndex < 0)
                {
                    // Timer path missed; force first wave.
                    StartNextWave();
                    return;
                }

                if (_waveIndex >= waves.Length - 1)
                {
                    _finished = true;
                    _running = false;
                    OnAllWavesCleared?.Invoke();
                }
                else
                {
                    _waitingDelay = true;
                    _timer = waves[Mathf.Min(_waveIndex + 1, waves.Length - 1)].delayBefore;
                }
            }
        }

        void StartNextWave()
        {
            EnsureDefaultWaves();
            _waveIndex++;
            if (_waveIndex >= waves.Length || enemyPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning($"[EdgeGap] WaveDirector cannot start wave {_waveIndex}: prefab/spawns/waves invalid → finish.", this);
                _finished = true;
                _running = false;
                OnAllWavesCleared?.Invoke();
                return;
            }

            var def = waves[_waveIndex];
            OnWaveStarted?.Invoke(_waveIndex + 1);
            Debug.Log($"[EdgeGap] Wave {_waveIndex + 1} start, count={def.count}", this);

            int spawned = 0;
            for (int i = 0; i < def.count; i++)
            {
                var spawn = spawnPoints[i % spawnPoints.Length];
                if (spawn == null)
                {
                    Debug.LogWarning($"[EdgeGap] WaveDirector spawn point {i} is null.", this);
                    continue;
                }

                var go = Instantiate(enemyPrefab, spawn.position + Vector3.up, spawn.rotation);
                go.name = $"Enemy_W{_waveIndex + 1}_{i + 1}";
                go.SetActive(true);

                var brain = go.GetComponent<SimpleEnemyBrain>();
                if (brain == null)
                    brain = go.AddComponent<SimpleEnemyBrain>();
                if (player != null)
                    brain.SetTarget(player);
                brain.OnDied += HandleEnemyDied;
                _alive.Add(brain);
                spawned++;
            }

            if (spawned == 0)
            {
                Debug.LogError("[EdgeGap] WaveDirector spawned 0 enemies.", this);
                _finished = true;
                _running = false;
                OnAllWavesCleared?.Invoke();
            }
        }

        void HandleEnemyDied(SimpleEnemyBrain brain)
        {
            _alive.Remove(brain);
        }

        void CleanupAlive()
        {
            for (int i = 0; i < _alive.Count; i++)
            {
                if (_alive[i] != null)
                    Destroy(_alive[i].gameObject);
            }
            _alive.Clear();
        }
    }
}
