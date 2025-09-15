using UnityEngine;
using TMPro;
using ArcadeBP;

public class Speedometer : MonoBehaviour
{
    public Transform player;
    public TextMeshProUGUI speedText;
    private ArcadeBikeController bikeController;

    void Start()
    {
        if (player == null)
        {
            Debug.LogWarning("Player not assigned! Trying to find player.", gameObject);
            player = GameObject.FindWithTag("Player")?.transform;
            if (player == null)
            {
                Debug.LogError("Player could not be found!", gameObject);
                return;
            }
        }

        if (speedText == null)
        {
            Debug.LogWarning("SpeedText not assigned! Trying to find TextMeshProUGUI.", gameObject);
            speedText = GetComponentInChildren<TextMeshProUGUI>();
        }

        bikeController = player.GetComponent<ArcadeBikeController>();
        if (bikeController == null)
        {
            Debug.LogError("Player has no ArcadeBikeController! Speed cannot be calculated.", player.gameObject);
            return;
        }

        speedText.text = "0 km/h";
        speedText.color = Color.white;
        Debug.Log($"Speedometer initialized - player: {player.name}, text: {speedText.text}", speedText.gameObject);
    }

    void Update()
    {
        if (bikeController == null || speedText == null) return;

        float speedMS = bikeController.bikeVelocity.magnitude;
        float speedKMH = speedMS * 3.6f;
        speedText.text = $"{speedKMH:F0} km/h";
    }
}