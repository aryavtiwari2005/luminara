using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using System.Collections;

namespace ArcadeBP
{
    public class LapSystem : MonoBehaviour
    {
        [Header("Lap Settings")]
        public List<Transform> racers; // Player + AIBikes
        public Cinemachine.CinemachineSmoothPath trackPath; // Track path
        public TextMeshProUGUI lapText; // UI text for lap display
        public TextMeshProUGUI positionText; // UI text for position
        public int maxLaps = 3; // Total laps in race
        public float effectiveLapDistance = 28.5f; // Observed distance per lap

        [Header("Countdown Settings")]
        public TextMeshProUGUI countdownText; // UI text for countdown
        public float countdownDuration = 4f; // Total time for 3,2,1,Go

        [Header("End Race Settings")]
        public GameObject resultsPanel; // UI panel for results screen
        public float slowMotionTimeScale = 0.3f; // Time scale for slow-motion
        public float slowMotionDuration = 3f; // Duration of slow-motion effect

        private List<RacerData> racerData;
        private bool raceStarted = false;
        private bool raceEnded = false;
        private float pathLength;

        [System.Serializable]
        private class RacerData
        {
            public Transform racer;
            public float pathPosition;
            public float prevPathPosition; // Track previous position for distance calculation
            public float totalDistanceTraveled; // Cumulative distance traveled
            public int lap;
            public ArcadeBikeController bikeController;
            public AIBikeController aiController;
            public Rigidbody rb;
            public RacerData(Transform r)
            {
                racer = r;
                pathPosition = 0f;
                prevPathPosition = 0f;
                totalDistanceTraveled = 0f;
                lap = 1;
                bikeController = r.GetComponent<ArcadeBikeController>();
                aiController = r.GetComponent<AIBikeController>();
                rb = r.GetComponent<Rigidbody>();
            }
        }

        void Start()
        {
            // Initialize racers
            if (racers == null || racers.Count == 0)
            {
                Debug.LogWarning("Racers list empty! Trying to find racers.", gameObject);
                racers = new List<Transform>();
                var player = GameObject.FindWithTag("Player")?.transform;
                if (player != null)
                    racers.Add(player);
                else
                    Debug.LogError("Player with tag 'Player' not found!", gameObject);
                var aiBikes = GameObject.FindGameObjectsWithTag("AIBike");
                foreach (var ai in aiBikes)
                    if (ai.transform != player)
                        racers.Add(ai.transform);
                Debug.Log($"Found {racers.Count} racers: {string.Join(", ", racers.Select(r => r.name))}", gameObject);
            }

            // Remove null or destroyed racers
            racers = racers.Where(r => r != null).ToList();
            if (racers.Count == 0)
            {
                Debug.LogError("No valid racers found! Disabling LapSystem.", gameObject);
                enabled = false;
                return;
            }

            // Validate inputs
            if (trackPath == null)
            {
                trackPath = FindObjectOfType<Cinemachine.CinemachineSmoothPath>();
                if (trackPath == null)
                {
                    Debug.LogError("TrackPath not found! Please assign a CinemachineSmoothPath.", gameObject);
                    enabled = false;
                    return;
                }
            }

            if (lapText == null)
            {
                Debug.LogWarning("LapText not assigned! Searching for TextMeshProUGUI with 'Lap' in name.", gameObject);
                lapText = FindObjectsOfType<TextMeshProUGUI>().FirstOrDefault(t => t.name.ToLower().Contains("lap"));
            }

            if (positionText == null)
            {
                Debug.LogWarning("PositionText not assigned! Searching for TextMeshProUGUI with 'Position' in name.", gameObject);
                positionText = FindObjectsOfType<TextMeshProUGUI>().FirstOrDefault(t => t.name.ToLower().Contains("position"));
            }

            if (countdownText == null)
            {
                Debug.LogWarning("CountdownText not assigned! Searching for TextMeshProUGUI with 'Countdown' in name.", gameObject);
                countdownText = FindObjectsOfType<TextMeshProUGUI>().FirstOrDefault(t => t.name.ToLower().Contains("countdown"));
            }

            if (resultsPanel == null)
            {
                Debug.LogWarning("ResultsPanel not assigned! Trying to find it.", gameObject);
                resultsPanel = GameObject.Find("ResultsCanvas") ?? GameObject.Find("ResultsPanel");
                if (resultsPanel == null)
                {
                    resultsPanel = FindObjectsOfType<Canvas>(true).Select(c => c.gameObject).FirstOrDefault(g => g.name.ToLower().Contains("results"));
                }
                if (resultsPanel != null)
                {
                    resultsPanel.SetActive(false);
                    Debug.Log($"ResultsPanel found and deactivated: {resultsPanel.name}, active: {resultsPanel.activeSelf}", resultsPanel);
                }
                else
                {
                    Debug.LogError("ResultsPanel not found! Please assign it manually.", gameObject);
                }
            }
            else
            {
                resultsPanel.SetActive(false);
                Debug.Log($"ResultsPanel assigned and deactivated: {resultsPanel.name}, active: {resultsPanel.activeSelf}", resultsPanel);
            }

            // Check track loop
            if (!trackPath.Looped)
            {
                Debug.LogWarning("TrackPath is not looped! Lap detection requires a looped path.", trackPath);
            }

            // Initialize racer data
            racerData = new List<RacerData>();
            for (int i = 0; i < racers.Count; i++)
            {
                if (racers[i] == null) continue;
                var data = new RacerData(racers[i]);
                data.pathPosition = trackPath.FindClosestPoint(racers[i].position, 0, -1, 10);
                data.prevPathPosition = data.pathPosition;
                racerData.Add(data);
                Debug.Log($"Racer initialized: {racers[i].name}, pathPosition: {data.pathPosition}, tag: {racers[i].tag}", racers[i].gameObject);
            }

            if (racerData.Count == 0)
            {
                Debug.LogError("No valid racer data initialized! Disabling LapSystem.", gameObject);
                enabled = false;
                return;
            }

            // Initialize path length
            pathLength = trackPath.PathLength;
            Debug.Log($"Track pathLength: {pathLength}. Effective lap distance: {effectiveLapDistance}. Adjust effectiveLapDistance if laps don't increment.", trackPath);

            // Initialize UI
            if (lapText != null)
            {
                lapText.text = $"Lap: 1/{maxLaps}";
                lapText.color = Color.black;
            }
            else
            {
                Debug.LogWarning("LapText is null! Lap UI will not update.", gameObject);
            }
            if (positionText != null)
            {
                positionText.text = "Position: --";
                positionText.color = Color.black;
            }
            else
            {
                Debug.LogWarning("PositionText is null! Position UI will not update.", gameObject);
            }
            if (countdownText != null)
            {
                countdownText.gameObject.SetActive(false); // Hide initially
            }
            else
            {
                Debug.LogWarning("CountdownText is null! Countdown UI will not display.", gameObject);
            }

            // Subscribe to finish line
            FinishLine.OnFinishLineCrossed += HandleFinishLineCrossed;
            Debug.Log("Subscribed to FinishLine.OnFinishLineCrossed", gameObject);

            // Start countdown
            StartCoroutine(CountdownSequence());
        }

        void OnDestroy()
        {
            FinishLine.OnFinishLineCrossed -= HandleFinishLineCrossed;
            Debug.Log("Unsubscribed from FinishLine.OnFinishLineCrossed", gameObject);
        }

        void HandleFinishLineCrossed(Transform racer)
        {
            if (racer == null)
            {
                Debug.LogWarning("FinishLine crossed by null racer!", gameObject);
                return;
            }

            var data = racerData.Find(d => d.racer == racer);
            if (data == null)
            {
                Debug.LogWarning($"Lap not incremented - racer: {racer.name}, data: null", racer.gameObject);
                return;
            }

            // Check if racer has traveled at least one effective lap distance
            if (data.totalDistanceTraveled >= effectiveLapDistance)
            {
                if (data.lap < maxLaps)
                {
                    data.lap++;
                    data.totalDistanceTraveled -= effectiveLapDistance; // Reset distance for next lap
                    Debug.Log($"Racer {data.racer.name} completed lap {data.lap}/{maxLaps}, distance traveled: {data.totalDistanceTraveled}/{effectiveLapDistance}", data.racer.gameObject);
                }
                else if (data.lap == maxLaps && !raceEnded && racer.CompareTag("Player"))
                {
                    // Player completed final lap
                    StartCoroutine(EndRaceSequence());
                    Debug.Log($"Player completed final lap! Ending race. Distance traveled: {data.totalDistanceTraveled}/{effectiveLapDistance}", racer.gameObject);
                }
            }
            else
            {
                Debug.Log($"Racer {data.racer.name} crossed finish line but hasn't completed a full lap. Distance traveled: {data.totalDistanceTraveled}/{effectiveLapDistance}", racer.gameObject);
            }
        }

        IEnumerator EndRaceSequence()
        {
            raceEnded = true;

            // Start slow-motion
            Time.timeScale = slowMotionTimeScale;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
            yield return new WaitForSecondsRealtime(slowMotionDuration);

            // Restore normal time
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            // Get player's final position
            var sortedRacers = racerData
                .Where(r => r.racer != null)
                .OrderByDescending(r => r.lap)
                .ThenByDescending(r => r.pathPosition)
                .ToList();
            int playerIndex = sortedRacers.FindIndex(r => r.racer != null && r.racer.CompareTag("Player"));
            int position = playerIndex >= 0 ? playerIndex + 1 : -1;
            string ordinal = position switch
            {
                1 => "1st Place",
                2 => "2nd Place",
                3 => "3rd Place",
                _ => $"{position}th Place"
            };

            // Disable all racers
            foreach (var data in racerData)
            {
                if (data.racer == null) continue;
                if (data.bikeController != null)
                    data.bikeController.enabled = false;
                if (data.aiController != null)
                    data.aiController.enabled = false;
                if (data.rb != null)
                {
                    data.rb.velocity = Vector3.zero;
                    data.rb.angularVelocity = Vector3.zero;
                    data.rb.isKinematic = true;
                }
            }

            // Show results panel
            if (resultsPanel != null)
            {
                resultsPanel.SetActive(true);
                TextMeshProUGUI resultText = resultsPanel.GetComponentInChildren<TextMeshProUGUI>();
                if (resultText != null)
                    resultText.text = $"Race Finished!\nFinal Position: {ordinal}";
                Debug.Log($"ResultsPanel activated: {resultsPanel.name}, active: {resultsPanel.activeSelf}, text: {resultText?.text}", resultsPanel);
            }
            else
            {
                Debug.LogWarning("ResultsPanel is null! Cannot activate.", gameObject);
            }

            // Freeze game
            Time.timeScale = 0f;
            Debug.Log("Race ended. Game frozen.");
        }

        IEnumerator CountdownSequence()
        {
            // Pause all racers
            foreach (var data in racerData)
            {
                if (data.racer == null) continue;
                if (data.bikeController != null)
                {
                    data.bikeController.enabled = false;
                    Debug.Log($"Paused bikeController for {data.racer.name}", data.racer.gameObject);
                }
                if (data.aiController != null)
                {
                    data.aiController.enabled = false;
                    Debug.Log($"Paused aiController for {data.racer.name}", data.racer.gameObject);
                }
                if (data.rb != null)
                {
                    data.rb.velocity = Vector3.zero;
                    data.rb.angularVelocity = Vector3.zero;
                    data.rb.isKinematic = true;
                    Debug.Log($"Paused rigidbody for {data.racer.name}, isKinematic: {data.rb.isKinematic}", data.racer.gameObject);
                }
            }

            if (countdownText != null)
            {
                countdownText.gameObject.SetActive(true);
                countdownText.color = Color.white;

                Debug.Log("Starting countdown sequence", gameObject);
                countdownText.text = "3";
                yield return new WaitForSeconds(countdownDuration / 4);
                countdownText.text = "2";
                yield return new WaitForSeconds(countdownDuration / 4);
                countdownText.text = "1";
                yield return new WaitForSeconds(countdownDuration / 4);
                countdownText.text = "Go!";

                // Start race and fade text
                raceStarted = true;
                StartCoroutine(FadeCountdownText());

                // Resume all racers
                foreach (var data in racerData)
                {
                    if (data.racer == null) continue;
                    if (data.bikeController != null)
                    {
                        data.bikeController.enabled = true;
                        Debug.Log($"Resumed bikeController for {data.racer.name}", data.racer.gameObject);
                    }
                    if (data.aiController != null)
                    {
                        data.aiController.enabled = true;
                        Debug.Log($"Resumed aiController for {data.racer.name}", data.racer.gameObject);
                    }
                    if (data.rb != null)
                    {
                        data.rb.isKinematic = false;
                        data.rb.velocity = Vector3.zero;
                        data.rb.angularVelocity = Vector3.zero;
                        Debug.Log($"Resumed rigidbody for {data.racer.name}, isKinematic: {data.rb.isKinematic}", data.racer.gameObject);
                    }
                }
            }
            else
            {
                Debug.LogWarning("CountdownText is null! Starting race immediately.", gameObject);
                raceStarted = true;
                foreach (var data in racerData)
                {
                    if (data.racer == null) continue;
                    if (data.bikeController != null)
                        data.bikeController.enabled = true;
                    if (data.aiController != null)
                        data.aiController.enabled = true;
                    if (data.rb != null)
                    {
                        data.rb.isKinematic = false;
                        data.rb.velocity = Vector3.zero;
                        data.rb.angularVelocity = Vector3.zero;
                    }
                }
            }
        }

        IEnumerator FadeCountdownText()
        {
            float fadeTime = 0.5f;
            float timer = 0f;
            while (timer < fadeTime)
            {
                timer += Time.deltaTime;
                if (countdownText != null)
                    countdownText.color = new Color(1, 1, 1, 1 - timer / fadeTime);
                yield return null;
            }
            if (countdownText != null)
            {
                countdownText.gameObject.SetActive(false);
                Debug.Log("Countdown text faded and deactivated", gameObject);
            }
        }

        void Update()
        {
            if (!raceStarted || raceEnded || racerData == null || trackPath == null) return;

            foreach (var data in racerData)
            {
                if (data.racer == null) continue;

                float newPos = trackPath.FindClosestPoint(data.racer.position, 0, -1, 10);
                float normalizedPos = newPos / pathLength;

                // Calculate distance traveled (only count forward movement)
                float posDelta = newPos - data.prevPathPosition;
                if (posDelta < -pathLength / 2)
                    posDelta += pathLength;
                else if (posDelta > pathLength / 2)
                    posDelta -= pathLength;
                if (posDelta > 0)
                    data.totalDistanceTraveled += posDelta;

                data.prevPathPosition = newPos;
                data.pathPosition = newPos + (data.lap - 1) * pathLength;
            }

            // Update position
            var sortedRacers = racerData
                .Where(r => r.racer != null)
                .OrderByDescending(r => r.lap)
                .ThenByDescending(r => r.pathPosition)
                .ToList();

            // Update lap UI
            var playerData = racerData.Find(r => r.racer != null && r.racer.CompareTag("Player"));
            if (playerData != null && lapText != null)
            {
                lapText.text = $"Lap: {playerData.lap}/{maxLaps}";
            }
            else if (lapText != null)
            {
                lapText.text = "Lap: --";
                Debug.LogWarning("PlayerData or lapText null! Lap UI not updated.", gameObject);
            }

            // Update position UI
            if (playerData != null && positionText != null)
            {
                int playerIndex = sortedRacers.FindIndex(r => r.racer != null && r.racer.CompareTag("Player"));
                if (playerIndex >= 0)
                {
                    int position = playerIndex + 1;
                    string ordinal = position switch
                    {
                        1 => "1st",
                        2 => "2nd",
                        3 => "3rd",
                        _ => $"{position}th"
                    };
                    positionText.text = $"Position: {ordinal}";
                }
                else
                {
                    positionText.text = "Position: --";
                    Debug.LogWarning("Player not found in sorted racers!", gameObject);
                }
            }
            else
            {
                if (positionText != null)
                    positionText.text = "Position: --";
                Debug.LogWarning("PlayerData or positionText null!", gameObject);
            }
        }
    }
}