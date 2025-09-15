using UnityEngine;

namespace ArcadeBP
{
    public class ShadowTrailTrigger : MonoBehaviour
    {
        public ArcadeBikeController owner; // Bike that instantiated this trigger

        private void Start()
        {
            // Destroy trigger after particle lifetime (0.5s)
            Destroy(gameObject, 0.5f);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Check if the collider belongs to a bike
            ArcadeBikeController bike = other.GetComponentInParent<ArcadeBikeController>();
            if (bike == null || !bike.IsShadowRealmActive || bike == owner)
            {
                Debug.Log($"Trigger hit by {other.name}, but no bike, not in Shadow Realm, or is owner. Bike: {(bike != null ? bike.gameObject.name : "null")}, IsShadowRealmActive: {(bike != null ? bike.IsShadowRealmActive : false)}, IsOwner: {(bike == owner)}", this);
                return;
            }

            // Reset speed
            if (bike.rb != null)
            {
                bike.rb.velocity = Vector3.zero;
                bike.rb.angularVelocity = Vector3.zero;
                Debug.Log($"Bike {bike.gameObject.name} hit shadow trail and lost speed. isAI: {bike.isAI}, velocity: {bike.rb.velocity}", bike.gameObject);
            }
        }
    }
}