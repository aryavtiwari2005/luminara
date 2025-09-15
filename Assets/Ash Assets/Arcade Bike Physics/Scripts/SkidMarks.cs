using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcadeBP
{
    public class SkidMarks : MonoBehaviour
    {
        private TrailRenderer skidMark;
        private ParticleSystem smoke;
        public ArcadeBikeController bikeController;

        private void Awake()
        {
            skidMark = GetComponent<TrailRenderer>();
            smoke = GetComponent<ParticleSystem>();

            // Auto-assign bikeController if not set in Inspector
            if (bikeController == null) bikeController = GetComponentInParent<ArcadeBikeController>();

            // Log errors if components are missing
            if (skidMark == null) Debug.LogError("TrailRenderer not found on " + gameObject.name);
            if (smoke == null) Debug.LogError("ParticleSystem not found on " + gameObject.name);
            if (bikeController == null) Debug.LogError("ArcadeBikeController not found for " + gameObject.name);

            // Initialize skidMark safely
            if (skidMark != null)
            {
                skidMark.emitting = false;
                if (bikeController != null)
                {
                    skidMark.startWidth = bikeController.skidWidth;
                }
            }
        }

        private void OnEnable()
        {
            if (skidMark != null) skidMark.enabled = true;
        }

        private void OnDisable()
        {
            if (skidMark != null) skidMark.enabled = false;
        }

        void FixedUpdate()
        {
            if (bikeController == null || skidMark == null || smoke == null) return;

            if (bikeController.grounded())
            {
                if (Mathf.Abs(bikeController.bikeVelocity.x) > 10)
                {
                    skidMark.emitting = true;
                }
                else
                {
                    skidMark.emitting = false;
                }
            }
            else
            {
                skidMark.emitting = false;
            }

            // Smoke control
            if (skidMark.emitting)
            {
                smoke.Play();
            }
            else
            {
                smoke.Stop();
            }
        }
    }
}