using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using TMPro;
using UnityEngine.UI;

namespace ArcadeBP
{
    public class ArcadeBikeController : MonoBehaviour
    {
        public enum groundCheck { rayCast, sphereCaste };
        public enum MovementMode { Velocity, AngularVelocity };
        public MovementMode movementMode;
        public groundCheck GroundCheck;
        public LayerMask drivableSurface;

        public float MaxSpeed, accelaration, turn;
        public Rigidbody rb, bikeBody;

        [HideInInspector]
        public RaycastHit hit;
        public AnimationCurve frictionCurve;
        public AnimationCurve turnCurve;
        public AnimationCurve leanCurve;
        public PhysicMaterial frictionMaterial;

        [Header("Visuals")]
        public Transform BodyMesh;
        public Transform Handle;
        public Transform[] Wheels = new Transform[2];
        [HideInInspector]
        public Vector3 bikeVelocity;

        [Range(-70, 70)]
        public float BodyTilt;

        [Header("Audio settings")]
        public AudioSource engineSound;
        [Range(0, 1)]
        public float minPitch;
        [Range(1, 5)]
        public float MaxPitch;
        public AudioSource SkidSound;

        public float skidWidth;

        [Header("AI Settings")]
        public bool isAI = false; // Set true for AI bikes

        [Header("Shadow Realm Settings")]
        public Volume shadowRealmVolume; // Reference to the PostProcessVolume (player only)
        public AudioSource shadowRealmAudio; // Ambiance sound for Shadow Realm (player only)
        public Material shadowRealmMaterial; // Material for Shadow Realm effect
        public ParticleSystem shadowTrailParticles; // Particle trail for Shadow Realm
        public GameObject shadowTrailTriggerPrefab; // Trigger collider for trail collision
        public Camera playerCamera; // Player's camera for culling mask (player only)
        public float maxShadowRealmDuration = 5f; // Max duration of Shadow Realm
        public float maxCooldownDuration = 10f; // Max cooldown time (empty to full)
        public float speedBoost = 1.5f; // Multiplier for MaxSpeed
        public float accelerationBoost = 1.5f; // Multiplier for acceleration
        public float turnBoost = 1.5f; // Multiplier for turn
        public float transitionDuration = 1f; // Duration for graphics and audio transitions (player only)

        [Header("UI Settings")]
        public TextMeshProUGUI statusText; // UI text for Shadow Realm status (player only)
        public Image usageBarFill; // UI bar for Shadow Realm usage time (player only)

        private float radius;
        [HideInInspector] public float horizontalInput;
        [HideInInspector] public float verticalInput;
        private Vector3 origin;

        private bool isShadowRealmActive = false;
        private float shadowRealmTimer = 0f;
        private float shadowRealmCooldownTimer = 0f;
        private float availableShadowRealmTime = 0f;
        private float initialFillAmount = 0f;
        private float cooldownTime = 0f;
        private float aiFillAmount = 1f; // Separate fill amount for AI
        private float originalMaxSpeed;
        private float originalAcceleration;
        private float originalTurn;

        private Vignette vignette;
        private ColorAdjustments colorAdjustments;
        private Coroutine transitionCoroutine;
        private Coroutine trailCoroutine;
        private Material originalBodyMaterial;
        private static List<ArcadeBikeController> allBikes = new List<ArcadeBikeController>();

        // Public accessors for AI
        public bool IsShadowRealmActive => isShadowRealmActive;
        public float ShadowRealmCooldownTimer => shadowRealmCooldownTimer;
        public float UsageBarFillAmount => isAI ? aiFillAmount : (usageBarFill != null ? usageBarFill.fillAmount : 1f);

        private void OnEnable()
        {
            allBikes.Add(this);
            Debug.Log($"Bike added to allBikes: {gameObject.name}, isAI: {isAI}, allBikes count: {allBikes.Count}", this);
        }

        private void OnDisable()
        {
            allBikes.Remove(this);
            Debug.Log($"Bike removed from allBikes: {gameObject.name}, allBikes count: {allBikes.Count}", this);
        }

        private void Start()
        {
            radius = rb.GetComponent<SphereCollider>().radius;
            if (movementMode == MovementMode.AngularVelocity)
            {
                Physics.defaultMaxAngularSpeed = 150;
            }
            rb.centerOfMass = Vector3.zero;

            // Store original stats
            originalMaxSpeed = MaxSpeed;
            originalAcceleration = accelaration;
            originalTurn = turn;

            // Store original material
            if (BodyMesh != null)
            {
                Renderer renderer = BodyMesh.GetComponent<Renderer>();
                if (renderer != null)
                {
                    originalBodyMaterial = renderer.material;
                    Debug.Log($"Original material stored for {gameObject.name}: {originalBodyMaterial.name}", this);
                }
                else
                {
                    Debug.LogError($"BodyMesh for {gameObject.name} has no Renderer component!", BodyMesh);
                }
            }
            else
            {
                Debug.LogError($"BodyMesh is not assigned for {gameObject.name}!", this);
            }

            // Validate shadowRealmMaterial
            if (shadowRealmMaterial == null)
            {
                Debug.LogError($"shadowRealmMaterial is not assigned for {gameObject.name}!", this);
            }

            // Validate shadowTrailParticles
            if (shadowTrailParticles != null)
            {
                shadowTrailParticles.Stop();
                shadowTrailParticles.Clear();
                int shadowTrailLayer = LayerMask.NameToLayer("ShadowTrail");
                if (shadowTrailLayer != -1)
                {
                    shadowTrailParticles.gameObject.layer = shadowTrailLayer;
                    Debug.Log($"shadowTrailParticles initialized for {gameObject.name}, layer: ShadowTrail", this);
                }
                else
                {
                    Debug.LogError($"ShadowTrail layer not found! Please add it in Tags and Layers.", this);
                }
            }
            else
            {
                Debug.LogWarning($"shadowTrailParticles not assigned for {gameObject.name}. Trail will not be visible.", this);
            }

            // Validate shadowTrailTriggerPrefab
            if (shadowTrailTriggerPrefab == null)
            {
                Debug.LogWarning($"shadowTrailTriggerPrefab not assigned for {gameObject.name}. Trail collisions will not work.", this);
            }

            // Validate playerCamera (player only)
            if (!isAI && playerCamera == null)
            {
                Debug.LogWarning($"playerCamera not assigned for {gameObject.name}. Trail visibility may not work correctly.", this);
            }

            // Initialize post-processing effects (player only)
            if (!isAI && shadowRealmVolume != null && shadowRealmVolume.profile != null)
            {
                shadowRealmVolume.profile.TryGet(out vignette);
                shadowRealmVolume.profile.TryGet(out colorAdjustments);
                if (vignette == null)
                    Debug.LogWarning("Vignette effect not found in ShadowRealmVolume profile.", this);
                if (colorAdjustments == null)
                    Debug.LogWarning("ColorAdjustments effect not found in ShadowRealmVolume profile.", this);
                Debug.Log("ShadowRealmVolume initialized successfully for player.", this);
            }
            else if (!isAI && shadowRealmVolume == null)
            {
                Debug.LogError("ShadowRealmVolume is not assigned for player. Please assign a Volume in the Inspector.", this);
            }

            // Initialize audio (player only)
            if (!isAI && shadowRealmAudio != null)
            {
                shadowRealmAudio.volume = 0f;
                shadowRealmAudio.Stop();
            }

            // Initialize UI (player only)
            if (!isAI)
            {
                if (statusText != null)
                    statusText.text = "Shadow Realm: Ready";
                if (usageBarFill != null)
                {
                    usageBarFill.fillAmount = 1f; // Start full
                    RectTransform rt = usageBarFill.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0, 0);
                    rt.anchorMax = new Vector2(1, 1);
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }

            // Initialize camera culling mask (player only)
            if (!isAI && playerCamera != null)
            {
                int shadowTrailLayer = LayerMask.NameToLayer("ShadowTrail");
                if (shadowTrailLayer != -1)
                {
                    playerCamera.cullingMask &= ~(1 << shadowTrailLayer); // Exclude ShadowTrail layer initially
                    Debug.Log($"Initialized culling mask for {gameObject.name}, ShadowTrail layer excluded, cullingMask: {playerCamera.cullingMask}", this);
                }
                else
                {
                    Debug.LogError("ShadowTrail layer not found! Cannot initialize culling mask.", this);
                }
            }
        }

        private void Update()
        {
            if (!isAI)
            {
                horizontalInput = Input.GetAxis("Horizontal");
                verticalInput = Input.GetAxis("Vertical");

                // Handle Shadow Realm cooldown (player)
                if (!isShadowRealmActive && shadowRealmCooldownTimer > 0)
                {
                    shadowRealmCooldownTimer -= Time.deltaTime;
                    if (usageBarFill != null)
                    {
                        float t = 1f - (shadowRealmCooldownTimer / cooldownTime);
                        usageBarFill.fillAmount = Mathf.Lerp(initialFillAmount, 1f, t);
                    }
                    if (statusText != null)
                        statusText.text = $"Shadow Realm: Cooldown {(int)shadowRealmCooldownTimer + 1}s";
                }
                else if (!isShadowRealmActive && shadowRealmCooldownTimer <= 0)
                {
                    if (usageBarFill != null)
                        usageBarFill.fillAmount = 1f;
                    if (statusText != null)
                        statusText.text = "Shadow Realm: Ready";
                }

                // Check for "L" key press (player)
                if (Input.GetKeyDown(KeyCode.L))
                {
                    if (!isShadowRealmActive && shadowRealmCooldownTimer <= 0 && (usageBarFill != null ? usageBarFill.fillAmount : 1f) > 0)
                    {
                        Debug.Log("L key pressed, attempting to activate Shadow Realm for player.", this);
                        ActivateShadowRealm();
                    }
                    else if (isShadowRealmActive)
                    {
                        Debug.Log("L key pressed, deactivating Shadow Realm early.", this);
                        DeactivateShadowRealm();
                    }
                }
            }
            else
            {
                // Handle Shadow Realm cooldown (AI)
                if (!isShadowRealmActive && shadowRealmCooldownTimer > 0)
                {
                    shadowRealmCooldownTimer -= Time.deltaTime;
                    float t = 1f - (shadowRealmCooldownTimer / cooldownTime);
                    aiFillAmount = Mathf.Lerp(initialFillAmount, 1f, t);
                }
                else if (!isShadowRealmActive && shadowRealmCooldownTimer <= 0)
                {
                    aiFillAmount = 1f;
                }
            }

            // Handle Shadow Realm duration
            if (isShadowRealmActive)
            {
                shadowRealmTimer -= Time.deltaTime;
                if (!isAI && usageBarFill != null)
                    usageBarFill.fillAmount = shadowRealmTimer / availableShadowRealmTime;
                if (isAI)
                    aiFillAmount = shadowRealmTimer / availableShadowRealmTime;
                if (!isAI && statusText != null)
                    statusText.text = $"Shadow Realm: {(shadowRealmTimer > 0 ? shadowRealmTimer : 0):F1}s";
                if (shadowRealmTimer <= 0)
                {
                    Debug.Log($"Shadow Realm timer expired for {gameObject.name}, isAI: {isAI}", this);
                    DeactivateShadowRealm();
                }
            }

            Visuals();
            AudioManager();
        }

        public void AudioManager()
        {
            engineSound.pitch = Mathf.Lerp(minPitch, MaxPitch, Mathf.Abs(bikeVelocity.z) / MaxSpeed);
            if (Mathf.Abs(bikeVelocity.x) > 10 && grounded())
            {
                SkidSound.mute = false;
            }
            else
            {
                SkidSound.mute = true;
            }
        }

        void FixedUpdate()
        {
            bikeVelocity = bikeBody.transform.InverseTransformDirection(bikeBody.velocity);

            if (Mathf.Abs(bikeVelocity.x) > 0)
            {
                frictionMaterial.dynamicFriction = frictionCurve.Evaluate(Mathf.Abs(bikeVelocity.x / 100));
            }

            if (grounded())
            {
                // --- STEERING LOGIC ---
                if (isAI)
                {
                    // AI STEERING: Use a simplified, direct torque application.
                    // The PID controller provides the exact steering input, so we don't need the turn curve.
                    float effectiveTurn = turn * (isShadowRealmActive ? turnBoost : 1f);
                    bikeBody.AddTorque(Vector3.up * horizontalInput * effectiveTurn * 10f, ForceMode.Force);
                }
                else
                {
                    // PLAYER STEERING: Keep the original curve-based feel for players.
                    float sign = Mathf.Sign(bikeVelocity.z);
                    if (Mathf.Abs(bikeVelocity.z) < 0.1f && Mathf.Abs(verticalInput) > 0.01f)
                    {
                        sign = Mathf.Sign(verticalInput);
                    }
                    float turnMultiplier = turnCurve.Evaluate(bikeVelocity.magnitude / MaxSpeed) * (isShadowRealmActive ? turnBoost : 1f);
                    float effectiveTurn = turn * turnMultiplier;
                    if (Mathf.Abs(verticalInput) > 0.1f || Mathf.Abs(bikeVelocity.z) > 1)
                    {
                        bikeBody.AddTorque(Vector3.up * horizontalInput * sign * effectiveTurn * 10f, ForceMode.Force);
                    }
                }
                
                // --- NEW: LATERAL VELOCITY DAMPING ---
                // This is a crucial addition to prevent side-slipping and make steering more predictable.
                // It calculates the sideways velocity and applies an opposing force to cancel it out.
                Vector3 lateralVelocity = transform.right * bikeVelocity.x;
                bikeBody.AddForce(-lateralVelocity * 2f, ForceMode.Acceleration); // The multiplier (2f) can be adjusted if needed


                if (Input.GetAxis("Jump") > 0.1f && !isAI)
                {
                    rb.constraints = RigidbodyConstraints.FreezeRotationX;
                }
                else
                {
                    rb.constraints = RigidbodyConstraints.None;
                }
                
                // --- FORWARD MOVEMENT (Unchanged) ---
                if (movementMode == MovementMode.AngularVelocity)
                {
                    if (Mathf.Abs(verticalInput) > 0.1f)
                    {
                        float effectiveMaxSpeed = MaxSpeed * (isShadowRealmActive ? speedBoost : 1f);
                        float effectiveAcceleration = accelaration * (isShadowRealmActive ? accelerationBoost : 1f);
                        rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, bikeBody.transform.right * verticalInput * effectiveMaxSpeed / radius, effectiveAcceleration * Time.deltaTime);
                    }
                }
                else if (movementMode == MovementMode.Velocity)
                {
                    if (Mathf.Abs(verticalInput) > 0.1f && Input.GetAxis("Jump") < 0.1f)
                    {
                        float effectiveMaxSpeed = MaxSpeed * (isShadowRealmActive ? speedBoost : 1f);
                        float effectiveAcceleration = accelaration * (isShadowRealmActive ? accelerationBoost : 1f);
                        rb.velocity = Vector3.Lerp(rb.velocity, bikeBody.transform.forward * verticalInput * effectiveMaxSpeed, effectiveAcceleration / 10 * Time.deltaTime);
                    }
                }

                bikeBody.MoveRotation(Quaternion.Slerp(bikeBody.rotation, Quaternion.FromToRotation(bikeBody.transform.up, hit.normal) * bikeBody.transform.rotation, 0.09f));
            }
            else
            {
                bikeBody.MoveRotation(Quaternion.Slerp(bikeBody.rotation, Quaternion.FromToRotation(bikeBody.transform.up, Vector3.up) * bikeBody.transform.rotation, 0.02f));
            }
        }

        public void Visuals()
        {
            Handle.localRotation = Quaternion.Slerp(Handle.localRotation, Quaternion.Euler(Handle.localRotation.eulerAngles.x,
                                   20 * horizontalInput, Handle.localRotation.eulerAngles.z), 15f * Time.deltaTime);

            Wheels[0].localRotation = rb.transform.localRotation;
            Wheels[1].localRotation = rb.transform.localRotation;

            if (bikeVelocity.z > 1)
            {
                BodyMesh.localRotation = Quaternion.Slerp(BodyMesh.localRotation, Quaternion.Euler(0,
                                   BodyMesh.localRotation.eulerAngles.y, BodyTilt * horizontalInput * leanCurve.Evaluate(bikeVelocity.z / MaxSpeed)), 4f * Time.deltaTime);
            }
            else
            {
                BodyMesh.localRotation = Quaternion.Slerp(BodyMesh.localRotation, Quaternion.Euler(0, 0, 0), 4f * Time.deltaTime);
            }
        }

        public bool grounded()
        {
            origin = rb.position + rb.GetComponent<SphereCollider>().radius * Vector3.up;
            var direction = -Vector3.up;
            var maxdistance = rb.GetComponent<SphereCollider>().radius + 0.3f;

            if (GroundCheck == groundCheck.rayCast)
            {
                if (Physics.Raycast(rb.position, direction, out hit, maxdistance, drivableSurface))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
            else if (GroundCheck == groundCheck.sphereCaste)
            {
                if (Physics.SphereCast(origin, radius + 0.15f, direction, out hit, maxdistance, drivableSurface))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
            else { return false; }
        }

        private void OnDrawGizmos()
        {
            radius = rb.GetComponent<SphereCollider>().radius;
            float width = 0.02f;
            if (!Application.isPlaying)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(rb.transform.position + ((radius + width) * Vector3.down), new Vector3(2 * radius, 2 * width, 4 * radius));
                if (GetComponent<BoxCollider>())
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawWireCube(transform.position, GetComponent<BoxCollider>().size);
                }
                if (GetComponent<CapsuleCollider>())
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawWireCube(transform.position, GetComponent<CapsuleCollider>().bounds.size);
                }
            }
        }

        public void ActivateShadowRealm()
        {
            // Calculate available time based on fill amount
            availableShadowRealmTime = UsageBarFillAmount * maxShadowRealmDuration;
            isShadowRealmActive = true;
            shadowRealmTimer = availableShadowRealmTime;

            // Apply stat boosts
            MaxSpeed = originalMaxSpeed * speedBoost;
            accelaration = originalAcceleration * accelerationBoost;
            turn = originalTurn * turnBoost;

            // Update UI (player only)
            if (!isAI)
            {
                if (statusText != null)
                    statusText.text = $"Shadow Realm: {shadowRealmTimer:F1}s";
                if (usageBarFill != null)
                    usageBarFill.fillAmount = shadowRealmTimer / availableShadowRealmTime;
            }

            // Apply Shadow Realm material
            if (BodyMesh != null && shadowRealmMaterial != null)
            {
                Renderer renderer = BodyMesh.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material = shadowRealmMaterial;
                    Debug.Log($"Applied shadowRealmMaterial to {gameObject.name}, isAI: {isAI}", this);
                }
                else
                {
                    Debug.LogError($"No Renderer on BodyMesh for {gameObject.name}!", BodyMesh);
                }
            }
            else
            {
                Debug.LogError($"BodyMesh or shadowRealmMaterial is null for {gameObject.name}! BodyMesh: {BodyMesh}, Material: {shadowRealmMaterial}", this);
            }

            // Update all bikes' materials
            foreach (var bike in allBikes)
            {
                if (bike == null || bike.BodyMesh == null) continue;
                Renderer renderer = bike.BodyMesh.GetComponent<Renderer>();
                if (renderer == null) continue;
                Material targetMaterial = bike.isShadowRealmActive ? bike.shadowRealmMaterial : bike.originalBodyMaterial;
                if (targetMaterial != null)
                {
                    renderer.material = targetMaterial;
                    Debug.Log($"Updated material for {bike.gameObject.name} to {(bike.isShadowRealmActive ? "shadowRealmMaterial" : "originalBodyMaterial")}, isAI: {bike.isAI}", bike);
                }
                else
                {
                    Debug.LogWarning($"Target material is null for {bike.gameObject.name}! isShadowRealmActive: {bike.isShadowRealmActive}", bike);
                }
            }

            // Start trail instantiation
            if (trailCoroutine != null)
                StopCoroutine(trailCoroutine);
            trailCoroutine = StartCoroutine(InstantiateTrail());
            Debug.Log($"Started trail coroutine for {gameObject.name}, isAI: {isAI}, shadowTrailParticles: {(shadowTrailParticles != null ? "assigned" : "null")}", this);

            // Adjust camera culling mask (player only)
            if (!isAI && playerCamera != null)
            {
                int shadowTrailLayer = LayerMask.NameToLayer("ShadowTrail");
                if (shadowTrailLayer != -1)
                {
                    playerCamera.cullingMask |= (1 << shadowTrailLayer); // Include ShadowTrail layer
                    Debug.Log($"Added ShadowTrail layer to culling mask for {gameObject.name}, cullingMask: {playerCamera.cullingMask}, ShadowTrail bit: {1 << shadowTrailLayer}", this);
                }
                else
                {
                    Debug.LogError("ShadowTrail layer not found! Cannot update culling mask.", this);
                }
            }

            // Start transition (player only)
            if (!isAI)
            {
                if (transitionCoroutine != null)
                    StopCoroutine(transitionCoroutine);
                transitionCoroutine = StartCoroutine(TransitionToShadowRealm());
            }

            Debug.Log($"Shadow Realm activated for {(isAI ? "AI" : "player")}. Duration: {availableShadowRealmTime:F1}s, Stats: Speed={MaxSpeed}, Accel={accelaration}, Turn={turn}, allBikes: {allBikes.Count}", this);
        }

        public void DeactivateShadowRealm()
        {
            isShadowRealmActive = false;

            // Revert stats
            MaxSpeed = originalMaxSpeed;
            accelaration = originalAcceleration;
            turn = originalTurn;

            // Calculate cooldown based on remaining fill amount
            initialFillAmount = UsageBarFillAmount;
            cooldownTime = (1f - initialFillAmount) * maxCooldownDuration;
            shadowRealmCooldownTimer = cooldownTime;
            if (!isAI && usageBarFill != null)
                usageBarFill.fillAmount = initialFillAmount;
            if (isAI)
                aiFillAmount = initialFillAmount;

            // Update UI (player only)
            if (!isAI)
            {
                if (statusText != null)
                    statusText.text = $"Shadow Realm: Cooldown {(int)shadowRealmCooldownTimer + 1}s";
            }

            // Revert material
            if (BodyMesh != null && originalBodyMaterial != null)
            {
                Renderer renderer = BodyMesh.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.material = originalBodyMaterial;
                else
                    Debug.LogError($"No Renderer on BodyMesh for {gameObject.name}!", BodyMesh);
            }
            else
            {
                Debug.LogError($"BodyMesh or originalBodyMaterial is null for {gameObject.name}! BodyMesh: {BodyMesh}, Material: {originalBodyMaterial}", this);
            }

            // Update all bikes' materials
            foreach (var bike in allBikes)
            {
                if (bike == null || bike.BodyMesh == null) continue;
                Renderer renderer = bike.BodyMesh.GetComponent<Renderer>();
                if (renderer == null) continue;
                Material targetMaterial = bike.isShadowRealmActive ? bike.shadowRealmMaterial : bike.originalBodyMaterial;
                if (targetMaterial != null)
                {
                    renderer.material = targetMaterial;
                    Debug.Log($"Updated material for {bike.gameObject.name} to {(bike.isShadowRealmActive ? "shadowRealmMaterial" : "originalBodyMaterial")}, isAI: {bike.isAI}", bike);
                }
                else
                {
                    Debug.LogWarning($"Target material is null for {bike.gameObject.name}! isShadowRealmActive: {bike.isShadowRealmActive}", bike);
                }
            }

            // Stop trail instantiation
            if (trailCoroutine != null)
            {
                StopCoroutine(trailCoroutine);
                trailCoroutine = null;
                Debug.Log($"Stopped trail coroutine for {gameObject.name}, isAI: {isAI}", this);
            }

            // Adjust camera culling mask (player only)
            if (!isAI && playerCamera != null)
            {
                int shadowTrailLayer = LayerMask.NameToLayer("ShadowTrail");
                if (shadowTrailLayer != -1)
                {
                    playerCamera.cullingMask &= ~(1 << shadowTrailLayer); // Exclude ShadowTrail layer
                    Debug.Log($"Removed ShadowTrail layer from culling mask for {gameObject.name}, cullingMask: {playerCamera.cullingMask}", this);
                }
            }

            // Start transition (player only)
            if (!isAI)
            {
                if (transitionCoroutine != null)
                    StopCoroutine(transitionCoroutine);
                transitionCoroutine = StartCoroutine(TransitionFromShadowRealm());
            }

            Debug.Log($"Shadow Realm deactivated for {(isAI ? "AI" : "player")}. Cooldown: {cooldownTime:F1}s, Initial Fill: {initialFillAmount}, allBikes: {allBikes.Count}", this);
        }

        private IEnumerator InstantiateTrail()
        {
            while (isShadowRealmActive)
            {
                // Instantiate particle trail
                if (shadowTrailParticles != null)
                {
                    Vector3 spawnPosition = transform.position - transform.forward * 4f; // Further back to avoid self-collision
                    ParticleSystem trail = Instantiate(shadowTrailParticles, spawnPosition, Quaternion.identity);
                    int shadowTrailLayer = LayerMask.NameToLayer("ShadowTrail");
                    if (shadowTrailLayer != -1)
                    {
                        trail.gameObject.layer = shadowTrailLayer;
                        trail.Play();
                        Debug.Log($"Instantiated shadow trail particles at {spawnPosition} for {gameObject.name}, isAI: {isAI}, layer: {trail.gameObject.layer}", trail.gameObject);
                    }
                    else
                    {
                        Debug.LogError($"ShadowTrail layer not found! Trail layer not set for {gameObject.name}, isAI: {isAI}", trail.gameObject);
                    }
                }
                else
                {
                    Debug.LogWarning($"shadowTrailParticles not assigned for {gameObject.name}, isAI: {isAI}. Trail not instantiated.", this);
                }

                // Instantiate trigger collider
                if (shadowTrailTriggerPrefab != null)
                {
                    Vector3 spawnPosition = transform.position - transform.forward * 4f;
                    GameObject trigger = Instantiate(shadowTrailTriggerPrefab, spawnPosition, Quaternion.identity);
                    BoxCollider collider = trigger.GetComponent<BoxCollider>();
                    if (collider != null)
                    {
                        collider.size = new Vector3(1.5f, 0.5f, 0.3f); // Smaller collider
                        ShadowTrailTrigger triggerScript = trigger.GetComponent<ShadowTrailTrigger>();
                        if (triggerScript != null)
                        {
                            triggerScript.owner = this;
                            Debug.Log($"Instantiated shadow trail trigger at {spawnPosition} for {gameObject.name}, isAI: {isAI}, owner assigned", trigger);
                        }
                        else
                        {
                            Debug.LogWarning($"ShadowTrailTrigger script not found on trigger for {gameObject.name}, isAI: {isAI}", this);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"BoxCollider not found on shadowTrailTriggerPrefab for {gameObject.name}, isAI: {isAI}", this);
                    }
                }
                else
                {
                    Debug.LogWarning($"shadowTrailTriggerPrefab not assigned for {gameObject.name}, isAI: {isAI}. Trigger not instantiated.", this);
                }

                yield return new WaitForSeconds(0.6f); // Increased interval to reduce overlap
            }
            Debug.Log($"Trail coroutine ended for {gameObject.name}, isAI: {isAI}", this);
        }

        private IEnumerator TransitionToShadowRealm()
        {
            float elapsedTime = 0f;

            // Enable effects
            if (vignette != null)
                vignette.active = true;
            if (colorAdjustments != null)
                colorAdjustments.active = true;
            RenderSettings.fog = true;

            // Store initial values
            float startVignetteIntensity = vignette != null ? vignette.intensity.value : 0f;
            float startPostExposure = colorAdjustments != null ? colorAdjustments.postExposure.value : 0f;
            float startContrast = colorAdjustments != null ? colorAdjustments.contrast.value : 0f;
            float startSaturation = colorAdjustments != null ? colorAdjustments.saturation.value : 0f;
            float startFogDensity = RenderSettings.fogDensity;
            float startAudioVolume = shadowRealmAudio != null ? shadowRealmAudio.volume : 0f;

            // Target values
            float targetVignetteIntensity = 0.2f;
            float targetPostExposure = -1.0f;
            float targetContrast = 0.1f;
            float targetSaturation = -50f;
            float targetFogDensity = 0.05f;
            float targetAudioVolume = 1.0f;

            // Start audio
            if (shadowRealmAudio != null && !shadowRealmAudio.isPlaying)
                shadowRealmAudio.Play();

            while (elapsedTime < transitionDuration)
            {
                elapsedTime += Time.deltaTime;
                float t = elapsedTime / transitionDuration;

                // Lerp graphics
                if (vignette != null)
                    vignette.intensity.value = Mathf.Lerp(startVignetteIntensity, targetVignetteIntensity, t);
                if (colorAdjustments != null)
                {
                    colorAdjustments.postExposure.value = Mathf.Lerp(startPostExposure, targetPostExposure, t);
                    colorAdjustments.contrast.value = Mathf.Lerp(startContrast, targetContrast, t);
                    colorAdjustments.saturation.value = Mathf.Lerp(startSaturation, targetSaturation, t);
                }
                RenderSettings.fogDensity = Mathf.Lerp(startFogDensity, targetFogDensity, t);

                // Lerp audio
                if (shadowRealmAudio != null)
                    shadowRealmAudio.volume = Mathf.Lerp(startAudioVolume, targetAudioVolume, t);

                yield return null;
            }

            // Ensure final values
            if (vignette != null)
                vignette.intensity.value = targetVignetteIntensity;
            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.value = targetPostExposure;
                colorAdjustments.contrast.value = targetContrast;
                colorAdjustments.saturation.value = targetSaturation;
            }
            RenderSettings.fogDensity = targetFogDensity;
            if (shadowRealmAudio != null)
                shadowRealmAudio.volume = targetAudioVolume;
        }

        private IEnumerator TransitionFromShadowRealm()
        {
            float elapsedTime = 0f;

            // Store initial values
            float startVignetteIntensity = vignette != null ? vignette.intensity.value : 0.2f;
            float startPostExposure = colorAdjustments != null ? colorAdjustments.postExposure.value : -1.0f;
            float startContrast = colorAdjustments != null ? colorAdjustments.contrast.value : 0.1f;
            float startSaturation = colorAdjustments != null ? colorAdjustments.saturation.value : -50f;
            float startFogDensity = RenderSettings.fogDensity;
            float startAudioVolume = shadowRealmAudio != null ? shadowRealmAudio.volume : 1.0f;

            // Target values
            float targetVignetteIntensity = 0f;
            float targetPostExposure = 0f;
            float targetContrast = 0f;
            float targetSaturation = 0f;
            float targetFogDensity = 0f;
            float targetAudioVolume = 0f;

            while (elapsedTime < transitionDuration)
            {
                elapsedTime += Time.deltaTime;
                float t = elapsedTime / transitionDuration;

                // Lerp graphics
                if (vignette != null)
                    vignette.intensity.value = Mathf.Lerp(startVignetteIntensity, targetVignetteIntensity, t);
                if (colorAdjustments != null)
                {
                    colorAdjustments.postExposure.value = Mathf.Lerp(startPostExposure, targetPostExposure, t);
                    colorAdjustments.contrast.value = Mathf.Lerp(startContrast, targetContrast, t);
                    colorAdjustments.saturation.value = Mathf.Lerp(startSaturation, targetSaturation, t);
                }
                RenderSettings.fogDensity = Mathf.Lerp(startFogDensity, targetFogDensity, t);

                // Lerp audio
                if (shadowRealmAudio != null)
                    shadowRealmAudio.volume = Mathf.Lerp(startAudioVolume, targetAudioVolume, t);

                yield return null;
            }

            // Ensure final values and disable effects
            if (vignette != null)
            {
                vignette.intensity.value = targetVignetteIntensity;
                vignette.active = false;
            }
            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.value = targetPostExposure;
                colorAdjustments.contrast.value = targetContrast;
                colorAdjustments.saturation.value = targetSaturation;
                colorAdjustments.active = false;
            }
            RenderSettings.fogDensity = targetFogDensity;
            RenderSettings.fog = false;
            if (shadowRealmAudio != null)
            {
                shadowRealmAudio.volume = targetAudioVolume;
                shadowRealmAudio.Stop();
            }
        }
    }
}