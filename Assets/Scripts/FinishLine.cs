using UnityEngine;
using System;

namespace ArcadeBP
{
    public class FinishLine : MonoBehaviour
    {
        public static event Action<Transform> OnFinishLineCrossed;

        private void OnTriggerEnter(Collider other)
        {
            // Check if the collider belongs to a racer (Player or AIBike)
            if (other.CompareTag("Player") || other.CompareTag("AIBike"))
            {
                Transform racer = other.transform;
                OnFinishLineCrossed?.Invoke(racer);
                Debug.Log($"FinishLine crossed by {racer.name}", racer.gameObject);
            }
        }

        private void OnValidate()
        {
            // Ensure the GameObject has a trigger collider
            Collider collider = GetComponent<Collider>();
            if (collider == null)
            {
                Debug.LogWarning("FinishLine requires a Collider component! Adding BoxCollider.", gameObject);
                gameObject.AddComponent<BoxCollider>();
            }
            collider = GetComponent<Collider>();
            if (!collider.isTrigger)
            {
                collider.isTrigger = true;
                Debug.Log("FinishLine Collider set to trigger.", gameObject);
            }
        }
    }
}