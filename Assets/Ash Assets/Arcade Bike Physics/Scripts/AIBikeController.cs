using UnityEngine;
using Cinemachine;

namespace ArcadeBP
{
    public class AIBikeController : MonoBehaviour
    {
        [Header("Required Components")]
        public CinemachineSmoothPath trackPath;
        private ArcadeBikeController bikeController;
        private Rigidbody bikeBody;

        [Header("AI Tuning Knobs")]
        [Tooltip("How far the AI looks ahead on the path to determine its target.")]
        public float lookAheadDistance = 14f;
        
        [Tooltip("How aggressively the AI tries to steer towards its target. Lower this if the bike feels too twitchy.")]
        public float steerAggression = 2.5f;

        [Tooltip("How smoothly the AI's steering commands are applied. Higher values mean smoother, less jerky turns.")]
        public float steerDamping = 0.1f;

        [Tooltip("The speed the AI aims for in sharp turns. (As a fraction of Max Speed)")]
        [Range(0.1f, 1.0f)]
        public float corneringSpeed = 0.6f;

        [Tooltip("How sharp a corner needs to be before the AI slows down.")]
        public float corneringAngleThreshold = 30f;

        // Internal state variables
        private Vector3 targetPosition;
        private float desiredSteering;
        private float currentSteering;

        void Start()
        {
            bikeController = GetComponent<ArcadeBikeController>();
            // Crucially, we need the Rigidbody that the ArcadeBikeController applies torque to.
            bikeBody = bikeController.bikeBody; 

            if (trackPath == null || bikeController == null || bikeBody == null)
            {
                Debug.LogError("AI Controller is missing a required component (Track, Bike Controller, or Bike Body Rigidbody). Disabling.", this);
                enabled = false;
            }
        }

        void FixedUpdate()
        {
            if (!bikeController.grounded())
            {
                bikeController.horizontalInput = 0;
                return;
            }

            UpdateTargetPosition();
            PredictAndSteer();
            ControlThrottle();
        }

        // Calculates the point on the path the AI should aim for.
        void UpdateTargetPosition()
        {
            float currentPathPos = trackPath.FindClosestPoint(transform.position, 0, -1, 10);
            float targetPathPos = currentPathPos + lookAheadDistance;
            
            if (trackPath.Looped)
            {
                targetPathPos %= trackPath.PathLength;
            }
            else
            {
                targetPathPos = Mathf.Clamp(targetPathPos, 0, trackPath.PathLength);
            }
            
            targetPosition = trackPath.EvaluatePosition(targetPathPos);
        }

        // The core of the new AI. It predicts the future position and steers smoothly.
        void PredictAndSteer()
        {
            // 1. Predict where the bike will be in the near future if it continues on its current path.
            Vector3 predictedPosition = transform.position + (bikeBody.velocity * steerDamping);
            Quaternion predictedRotation = transform.rotation * Quaternion.Euler(0, bikeBody.angularVelocity.y * Mathf.Rad2Deg * steerDamping, 0);

            // 2. From that predicted future spot, calculate the vector to the target on the racing line.
            Vector3 vectorToTarget = targetPosition - predictedPosition;
            
            // 3. Convert that vector into a local direction relative to the bike's predicted future rotation.
            // THIS IS THE CORRECTED LINE:
            Vector3 localDirectionToTarget = Quaternion.Inverse(predictedRotation) * vectorToTarget;

            // 4. The desired steering is based on how far left or right the target is.
            desiredSteering = Mathf.Clamp(localDirectionToTarget.x * steerAggression, -1f, 1f);
            
            // 5. Smoothly apply the steering. Instead of snapping to the desired value, we glide towards it.
            currentSteering = Mathf.Lerp(currentSteering, desiredSteering, 1f - Mathf.Exp(-Time.fixedDeltaTime / steerDamping));
            
            bikeController.horizontalInput = currentSteering;
        }
        
        // Manages the AI's speed based on upcoming turns.
        void ControlThrottle()
        {
            float currentPathPos = trackPath.FindClosestPoint(transform.position, 0, -1, 10);
            Vector3 currentTangent = trackPath.EvaluateTangent(currentPathPos).normalized;
            Vector3 futureTangent = trackPath.EvaluateTangent(trackPath.Looped ? (currentPathPos + 20f) % trackPath.PathLength : Mathf.Clamp(currentPathPos + 20f, 0, trackPath.PathLength)).normalized;

            float turnAngle = Vector3.Angle(currentTangent, futureTangent);

            if (turnAngle > corneringAngleThreshold)
            {
                bikeController.verticalInput = corneringSpeed;
            }
            else
            {
                bikeController.verticalInput = 1.0f;
            }
        }

        void OnDrawGizmos()
        {
            if (Application.isPlaying)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(targetPosition, 1f);
                Gizmos.DrawLine(transform.position, targetPosition);
            }
        }
    }
}