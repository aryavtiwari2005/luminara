using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System.Linq;

public class PositionSystem : MonoBehaviour
{
    public List<Transform> racers; // Assign player and AI bikes
    public TextMeshProUGUI positionText; // Assign the position text
    public Cinemachine.CinemachineSmoothPath trackPath; // Assign the track path

    void Start()
    {
        if (racers == null || racers.Count == 0)
        {
            Debug.LogWarning("Racers list is empty! Please assign racers in the Inspector.", gameObject);
            racers = new List<Transform>();
            var player = GameObject.FindWithTag("Player")?.transform;
            if (player != null)
                racers.Add(player);
            // Optionally auto-find AIBikes by tag or other method
            var aiBikes = GameObject.FindGameObjectsWithTag("AIBike");
            foreach (var ai in aiBikes)
                if (ai.transform != player)
                    racers.Add(ai.transform);
        }

        if (positionText == null)
        {
            Debug.LogWarning("PositionText not assigned! Trying to find TextMeshProUGUI.", gameObject);
            positionText = GetComponentInChildren<TextMeshProUGUI>();
        }

        if (trackPath == null)
        {
            Debug.LogWarning("TrackPath not assigned! Trying to find CinemachineSmoothPath.", gameObject);
            trackPath = FindObjectOfType<Cinemachine.CinemachineSmoothPath>();
        }

        if (racers.Count == 0 || positionText == null || trackPath == null)
        {
            Debug.LogError("Failed to initialize PositionSystem! Ensure racers, positionText, and trackPath are set.", gameObject);
            return;
        }

        // Initialize text
        positionText.text = "Position: --";
        positionText.color = Color.white;
        Debug.Log($"PositionSystem initialized - racers: {racers.Count}, text: {positionText.text}, trackPath: {trackPath?.name}", positionText.gameObject);
    }

    void Update()
    {
        if (racers.Count == 0 || positionText == null || trackPath == null) return;

        // Calculate positions based on closest path point
        var racerPositions = new List<(Transform racer, float pathUnit)>();
        foreach (var racer in racers)
        {
            if (racer == null) continue;
            float closestUnit = trackPath.FindClosestPoint(racer.position, 0, -1, 10);
            racerPositions.Add((racer, closestUnit));
        }

        // Sort by pathUnit (descending, as higher means further along path)
        racerPositions.Sort((a, b) => b.pathUnit.CompareTo(a.pathUnit));

        // Find player position
        int playerIndex = racerPositions.FindIndex(r => r.racer.CompareTag("Player"));
        if (playerIndex >= 0)
        {
            int position = playerIndex + 1; // 1-based position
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
        }

        // Debug.Log($"PositionSystem updated - position: {positionText.text}, racers: {string.Join(", ", racerPositions.Select(r => $"{r.racer.name}: {r.pathUnit:F2}"))}", positionText.gameObject);
    }
}