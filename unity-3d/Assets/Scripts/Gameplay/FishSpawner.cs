using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    public class FishSpawner : MonoBehaviour
    {
        [System.Serializable]
        public struct FishSpawnConfig
        {
            public string speciesName;
            public GameObject prefab;
            public int multiplier;
            public float health;
            public float speed;
            public bool isBoss;
            public Color popupColor;
            public float spawnWeight;
        }

        [Header("Species Database")]
        [SerializeField] private List<FishSpawnConfig> fishConfigs = new List<FishSpawnConfig>();

        [Header("Spawn Rate")]
        [SerializeField] private float minSpawnInterval = 0.8f;
        [SerializeField] private float maxSpawnInterval = 1.8f;
        [SerializeField] private int maxSimultaneousFish = 30;

        [Header("Play Area Bounds (3D Depth)")]
        [SerializeField] private float xMin = -16f;
        [SerializeField] private float xMax = 16f;
        [SerializeField] private float yMin = -3f;
        [SerializeField] private float yMax = 8f;
        [SerializeField] private float zMin = 10f;
        [SerializeField] private float zMax = 30f;

        private List<GameObject> _activeFish = new List<GameObject>();
        private Coroutine _spawnRoutine;

        private void Start()
        {
            _spawnRoutine = StartCoroutine(SpawnLoop());
        }

        private IEnumerator SpawnLoop()
        {
            // Initial burst of varied fish across screen
            for (int i = 0; i < 10; i++)
            {
                SpawnRandomFish();
            }

            while (true)
            {
                yield return new WaitForSeconds(Random.Range(minSpawnInterval, maxSpawnInterval));

                // Clean nulls from active list
                _activeFish.RemoveAll(item => item == null);

                if (_activeFish.Count < maxSimultaneousFish)
                {
                    float roll = Random.value;
                    if (roll < 0.35f)
                    {
                        // School formation crossing together
                        StartCoroutine(SpawnSchoolRoutine());
                    }
                    else if (roll < 0.50f)
                    {
                        // Wave curve formation
                        StartCoroutine(SpawnWaveFormationRoutine());
                    }
                    else
                    {
                        // Single creature on natural arc
                        SpawnRandomFish();
                    }
                }
            }
        }

        public void SpawnRandomFish()
        {
            if (fishConfigs == null || fishConfigs.Count == 0) return;

            FishSpawnConfig config = SelectRandomConfig();
            if (config.prefab == null) return;

            Vector3[] path = GenerateCrossingPath(config.isBoss);
            SpawnFishInstance(config, path);
        }

        private IEnumerator SpawnSchoolRoutine()
        {
            if (fishConfigs.Count == 0) yield break;

            var smallConfigs = fishConfigs.FindAll(c => !c.isBoss && c.multiplier <= 10);
            if (smallConfigs.Count == 0) smallConfigs = fishConfigs;

            var config = smallConfigs[Random.Range(0, smallConfigs.Count)];
            Vector3[] basePath = GenerateCrossingPath(false);
            int count = Random.Range(4, 8);

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1.2f, 1.2f), Random.Range(-0.3f, 0.3f));
                Vector3[] schoolPath = new Vector3[basePath.Length];
                for (int p = 0; p < basePath.Length; p++)
                {
                    schoolPath[p] = basePath[p] + offset;
                }

                SpawnFishInstance(config, schoolPath);
                yield return new WaitForSeconds(Random.Range(0.18f, 0.35f));
            }
        }

        private IEnumerator SpawnWaveFormationRoutine()
        {
            if (fishConfigs.Count == 0) yield break;

            var midConfigs = fishConfigs.FindAll(c => !c.isBoss && c.multiplier >= 4 && c.multiplier <= 20);
            if (midConfigs.Count == 0) midConfigs = fishConfigs;

            var config = midConfigs[Random.Range(0, midConfigs.Count)];
            Vector3[] basePath = GenerateCrossingPath(false);
            int count = Random.Range(3, 5);

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(0f, (i - count * 0.5f) * 1.2f, 0f);
                Vector3[] wavePath = new Vector3[basePath.Length];
                for (int p = 0; p < basePath.Length; p++)
                {
                    wavePath[p] = basePath[p] + offset;
                }

                SpawnFishInstance(config, wavePath);
                yield return new WaitForSeconds(0.25f);
            }
        }

        private void SpawnFishInstance(FishSpawnConfig config, Vector3[] path)
        {
            if (path == null || path.Length == 0) return;

            GameObject fishObj = Instantiate(config.prefab, path[0], Quaternion.identity, transform);
            
            var creature = fishObj.GetComponent<FishCreature>();
            if (creature == null) creature = fishObj.AddComponent<FishCreature>();
            creature.Setup(config.speciesName, config.multiplier, config.health, config.isBoss, config.popupColor);

            var mover = fishObj.GetComponent<FishPathMovement>();
            if (mover == null) mover = fishObj.AddComponent<FishPathMovement>();
            mover.InitializePath(path, config.speed);

            _activeFish.Add(fishObj);
        }

        private FishSpawnConfig SelectRandomConfig()
        {
            float totalWeight = 0f;
            foreach (var cfg in fishConfigs) totalWeight += cfg.spawnWeight;

            float r = Random.Range(0f, totalWeight);
            float current = 0f;

            foreach (var cfg in fishConfigs)
            {
                current += cfg.spawnWeight;
                if (r <= current) return cfg;
            }

            return fishConfigs[0];
        }

        private Vector3[] GenerateCrossingPath(bool isBoss)
        {
            // Pick entrance style:
            // 0: Left to Right across screen
            // 1: Right to Left across screen
            // 2: Top-Left to Bottom-Right or Top-Right to Bottom-Left
            int style = Random.Range(0, 3);
            
            float startX, endX, startY, endY, midY1, midY2;
            float z = Random.Range(zMin, zMax);

            if (style == 0) // Left to Right
            {
                startX = xMin - 4f;
                endX = xMax + 4f;
                startY = Random.Range(yMin, yMax);
                endY = Random.Range(yMin, yMax);
                midY1 = startY + Random.Range(-4f, 4f);
                midY2 = endY + Random.Range(-4f, 4f);
            }
            else if (style == 1) // Right to Left
            {
                startX = xMax + 4f;
                endX = xMin - 4f;
                startY = Random.Range(yMin, yMax);
                endY = Random.Range(yMin, yMax);
                midY1 = startY + Random.Range(-4f, 4f);
                midY2 = endY + Random.Range(-4f, 4f);
            }
            else // Diagonal or Top Entrance
            {
                bool fromLeft = Random.value > 0.5f;
                startX = fromLeft ? xMin - 3f : xMax + 3f;
                endX = fromLeft ? xMax + 3f : xMin - 3f;
                startY = yMax + 3f;
                endY = Random.Range(yMin, yMax * 0.5f);
                midY1 = (startY + endY) * 0.6f;
                midY2 = (startY + endY) * 0.3f;
            }

            midY1 = Mathf.Clamp(midY1, yMin - 1f, yMax + 2f);
            midY2 = Mathf.Clamp(midY2, yMin - 1f, yMax + 2f);

            int waypointsCount = 5;
            Vector3[] path = new Vector3[waypointsCount];
            path[0] = new Vector3(startX, startY, z);
            path[1] = new Vector3(Mathf.Lerp(startX, endX, 0.25f), midY1, z);
            path[2] = new Vector3(Mathf.Lerp(startX, endX, 0.50f), (midY1 + midY2) * 0.5f, z);
            path[3] = new Vector3(Mathf.Lerp(startX, endX, 0.75f), midY2, z);
            path[4] = new Vector3(endX, endY, z);

            return path;
        }

        public void SetConfigs(List<FishSpawnConfig> configs)
        {
            fishConfigs = configs;
        }
    }
}

