using System;
using System.Collections;
using LaserGridAR.AR;
using LaserGridAR.Combat;
using LaserGridAR.Core;
using LaserGridAR.Networking;
using UnityEngine;

namespace LaserGridAR.PvE
{
    /// <summary>
    /// Solo Mode (PvE Wave Defense):
    /// Escalating waves up to Wave 100, spawning rotating Boss archetypes every 5 waves,
    /// tracking solo 500 HP + Energy Shield, and awarding XP & L-Bucks.
    /// </summary>
    public class WaveDefenseManager : MonoBehaviour
    {
        public static WaveDefenseManager Instance { get; private set; }

        public const int MaxWave = 100;

        public int CurrentWave { get; private set; }
        public int DronesRemaining { get; private set; }
        public float SoloHealth { get; private set; } = NetworkPlayerAvatar.DefaultMaxHealth;
        public float SoloShield { get; private set; } = 0f;
        public int SoloEliminations { get; private set; }
        public DroneAIController ActiveBoss { get; private set; }

        public event Action<int, bool> OnWaveStarted; // wave, isBossWave
        public event Action<float> OnSoloDamaged;
        public event Action OnSoloRunEnded;

        private bool _running;
        private Coroutine _waveLoopCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void StartSoloRun()
        {
            StopSoloRun();
            SoloHealth = NetworkPlayerAvatar.DefaultMaxHealth;
            SoloShield = 0f;
            SoloEliminations = 0;
            CurrentWave = 0;
            _running = true;
            _waveLoopCoroutine = StartCoroutine(WaveLoop());
        }

        public void StopSoloRun()
        {
            _running = false;
            if (_waveLoopCoroutine != null)
            {
                StopCoroutine(_waveLoopCoroutine);
                _waveLoopCoroutine = null;
            }
            ClearAllDrones();
        }

        public void DamageSoloPlayer(float amount, Vector3 sourceWorldPos)
        {
            if (!_running) return;
            float rem = amount;
            if (SoloShield > 0f)
            {
                float absorbed = Mathf.Min(SoloShield, rem);
                SoloShield -= absorbed;
                rem -= absorbed;
            }
            SoloHealth = Mathf.Max(0f, SoloHealth - rem);
            Handheld.Vibrate();
            OnSoloDamaged?.Invoke(rem);

            if (SoloHealth <= 0f)
            {
                FinishSoloRun(false);
            }
        }

        public void HealSoloPlayer(float amount)
        {
            SoloHealth = Mathf.Min(NetworkPlayerAvatar.DefaultMaxHealth, SoloHealth + amount);
        }

        public void AddSoloShield(float amount)
        {
            SoloShield = Mathf.Min(NetworkPlayerAvatar.DefaultMaxShield, SoloShield + amount);
        }

        public void SpawnBonusMinionNear(Vector3 pos)
        {
            if (!_running) return;
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            if (cam == null) return;
            SpawnSingleDrone(DroneArchetype.Scout, CurrentWave, pos + UnityEngine.Random.insideUnitSphere * 1.2f, cam.transform);
        }

        private IEnumerator WaveLoop()
        {
            Camera cam = ARSessionController.Instance != null ? ARSessionController.Instance.ARCamera : Camera.main;
            while (_running && CurrentWave < MaxWave)
            {
                CurrentWave++;
                bool isBossWave = (CurrentWave % 5 == 0);
                OnWaveStarted?.Invoke(CurrentWave, isBossWave);

                yield return new WaitForSeconds(2.0f);
                if (!_running) yield break;

                int droneCount = isBossWave ? Mathf.Clamp(2 + CurrentWave / 10, 2, 6) : Mathf.Clamp(3 + CurrentWave, 3, 18);

                if (isBossWave)
                {
                    int bossIdx = ((CurrentWave / 5) - 1) % 4;
                    SpawnBoss((BossArchetype)bossIdx, CurrentWave, cam != null ? cam.transform : transform);
                }

                for (int i = 0; i < droneCount; i++)
                {
                    if (!_running) yield break;
                    DroneArchetype dtype = PickArchetypeForWave(CurrentWave);
                    Vector3 spawnPos = ComputeARSpawnPosition(cam != null ? cam.transform : transform, 3.8f, 6.5f);
                    SpawnSingleDrone(dtype, CurrentWave, spawnPos, cam != null ? cam.transform : transform);
                    yield return new WaitForSeconds(0.45f);
                }

                // Wait until wave cleared
                while (_running && DronesRemaining > 0)
                {
                    yield return null;
                }

                if (!_running) yield break;

                // Wave clear rewards
                var p = SaveSystem.Load();
                p.LBucks += isBossWave ? 120 : 25 + CurrentWave * 3;
                p.TotalXP += isBossWave ? 220 : 60 + CurrentWave * 8;
                if (CurrentWave > p.HighestWaveReached) p.HighestWaveReached = CurrentWave;
                if (isBossWave) p.SupplyDropsCount += 1;
                SaveSystem.Save();

                HealSoloPlayer(125f);
                yield return new WaitForSeconds(2.5f);
            }

            if (_running && CurrentWave >= MaxWave)
            {
                FinishSoloRun(true);
            }
        }

        private void SpawnSingleDrone(DroneArchetype type, int wave, Vector3 worldPos, Transform playerCam)
        {
            var go = new GameObject($"Drone_{type}_{wave}_{DronesRemaining}");
            go.transform.position = worldPos;
            var ai = go.AddComponent<DroneAIController>();
            DronesRemaining++;
            ai.InitDrone($"drone_{Guid.NewGuid():N}", type, wave, playerCam, OnDroneDestroyed);
        }

        private void SpawnBoss(BossArchetype bossType, int wave, Transform playerCam)
        {
            Vector3 worldPos = ComputeARSpawnPosition(playerCam, 5.0f, 7.0f);
            var go = new GameObject($"Boss_{bossType}_W{wave}");
            go.transform.position = worldPos;
            var ai = go.AddComponent<DroneAIController>();
            DronesRemaining++;
            ActiveBoss = ai;
            ai.InitBoss($"boss_{Guid.NewGuid():N}", bossType, wave, playerCam, d =>
            {
                if (ActiveBoss == d) ActiveBoss = null;
                OnDroneDestroyed(d);
            });
        }

        private void OnDroneDestroyed(DroneAIController d)
        {
            DronesRemaining = Mathf.Max(0, DronesRemaining - 1);
            SoloEliminations++;
            var p = SaveSystem.Load();
            p.TotalEliminations++;
            p.TotalXP += d.IsBoss ? 150 : 20;
            SaveSystem.Save();
        }

        private void FinishSoloRun(bool victoryWave100)
        {
            _running = false;
            ClearAllDrones();
            var p = SaveSystem.Load();
            p.MatchesPlayed++;
            if (victoryWave100)
            {
                p.Wins++;
                p.LBucks += 1000;
                p.SupplyDropsCount += 3;
            }
            SaveSystem.Save();

            if (NetworkMatchManager.Instance != null && NetworkMatchManager.Instance.IsServer)
            {
                NetworkMatchManager.Instance.EndMatchServer();
            }
            OnSoloRunEnded?.Invoke();
        }

        private void ClearAllDrones()
        {
            var copy = new System.Collections.Generic.List<DroneAIController>(DroneAIController.ActiveDrones);
            foreach (var d in copy)
            {
                if (d != null) Destroy(d.gameObject);
            }
            DronesRemaining = 0;
            ActiveBoss = null;
        }

        private DroneArchetype PickArchetypeForWave(int wave)
        {
            float r = UnityEngine.Random.value;
            if (wave >= 8 && r > 0.78f) return DroneArchetype.Sniper;
            if (wave >= 5 && r > 0.56f) return DroneArchetype.Bomber;
            if (wave >= 3 && r > 0.32f) return DroneArchetype.Interceptor;
            return DroneArchetype.Scout;
        }

        private Vector3 ComputeARSpawnPosition(Transform playerCam, float minDist, float maxDist)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(minDist, maxDist);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, UnityEngine.Random.Range(-0.2f, 0.9f), Mathf.Sin(angle) * dist);
            return playerCam.position + offset;
        }
    }
}
