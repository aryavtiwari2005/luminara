using UnityEngine;
using TMPro;

namespace ArcadeBP
{
    public class AIBikeMarker : MonoBehaviour
    {
        public Transform player; // Assign the player bike
        public TMP_Text distanceText; // Assign the TMP text (world-space)
        public Transform marker; // Assign the marker Quad
        public string bikeName = "AI Bike"; // Set name in Inspector
        public float heightOffset = 2f; // Height above bike
        public float textScale = 0.025f; // Base scale for text

        private Camera mainCamera;

        void Start()
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                Debug.LogError("Main Camera not found! Ensure a Camera is tagged 'MainCamera'.", gameObject);
                return;
            }

            if (player == null)
            {
                Debug.LogWarning("Player not assigned! Trying to find player.", gameObject);
                player = GameObject.FindWithTag("Player")?.transform;
                if (player == null)
                {
                    Debug.LogError("Player could not be found! Please assign or tag a GameObject as 'Player'.", gameObject);
                }
            }
            if (distanceText == null)
            {
                Debug.LogWarning("DistanceText not assigned! Trying to find TextMeshPro component.", gameObject);
                distanceText = GetComponentInChildren<TMP_Text>();
            }
            if (marker == null)
            {
                Debug.LogWarning("Marker not assigned! Trying to find child named 'Marker'.", gameObject);
                marker = transform.Find("Marker");
            }
            if (distanceText == null || marker == null)
            {
                Debug.LogError("Failed to initialize DistanceText or Marker! Please assign them in the Inspector.", gameObject);
                return;
            }

            // Force initial positions
            Vector3 bikePos = transform.parent.position;
            transform.position = bikePos + Vector3.up * heightOffset;

            // Initialize text
            distanceText.text = $"{bikeName}\n0.0 m";
            distanceText.color = Color.yellow;
            distanceText.fontSize = 14;
            distanceText.enableAutoSizing = false;

            // Initial text positioning and scale
            distanceText.transform.position = bikePos + Vector3.up * heightOffset; // Center on marker
            distanceText.transform.localScale = new Vector3(textScale, textScale, textScale);

            Debug.Log($"DistanceText initialized - text: {distanceText.text}, position: {distanceText.transform.position}, scale: {distanceText.transform.localScale}, fontSize: {distanceText.fontSize}, color: {distanceText.color}, font: {(distanceText.font != null ? distanceText.font.name : "None")}, isActive: {distanceText.gameObject.activeSelf}, bikePos: {bikePos}, markerPos: {marker.position}, player: {(player != null ? player.name : "None")}", distanceText.gameObject);
        }

        void LateUpdate()
        {
            if (mainCamera == null || marker == null || distanceText == null) return;

            // Position marker above bike
            Vector3 bikePos = transform.parent.position;
            transform.position = bikePos + Vector3.up * heightOffset;

            // Make marker face camera
            marker.rotation = Quaternion.LookRotation(mainCamera.transform.forward, Vector3.up);

            // Update distance text
            if (player != null)
            {
                float distance = Vector3.Distance(bikePos, player.position);
                distanceText.text = $"{bikeName}\n{distance:F1} m";

                // Position text at marker level (centered)
                Vector3 textPos = bikePos + Vector3.up * heightOffset;
                distanceText.transform.position = textPos;
                distanceText.transform.rotation = Quaternion.LookRotation(mainCamera.transform.forward, Vector3.up);

                // Adjust scale based on distance
                float camDistance = Vector3.Distance(mainCamera.transform.position, textPos);
                float textScaleFactor = camDistance / 6f;
                float textScaleClamped = textScale * Mathf.Clamp(textScaleFactor, 1f, 5f); // 0.025–0.125
                distanceText.transform.localScale = new Vector3(textScaleClamped, textScaleClamped, textScaleClamped);

                // Scale marker to fit text bounds
                distanceText.ForceMeshUpdate();
                Vector2 textBounds = new Vector2(distanceText.preferredWidth, distanceText.preferredHeight);
                float markerScale = textScaleClamped * Mathf.Max(textBounds.x, textBounds.y) * 0.035f; // Adjusted for two lines
                marker.localScale = new Vector3(markerScale, markerScale, 1f);
            }
            else
            {
                Debug.LogWarning("Player reference is null! Distance cannot update.", gameObject);
            }
        }
    }
}