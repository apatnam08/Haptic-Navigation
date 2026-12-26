using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;
using TMPro;
using System.Linq;

public class PlayerMover : MonoBehaviour
{
    public float speed = 2.6f;
    public float dodgeDistance = 1.5f;
    public float smallDodgeMultiplier = 1f;
    public Vector3 centerOffset = Vector3.zero;

    [Header("Distance / Intensity Debug Text")]
    public TMP_Text distanceText_Left;
    public TMP_Text distanceText_NW;
    public TMP_Text distanceText_NE;
    public TMP_Text distanceText_Right;

    public bool isMoving = true;
    private bool canDodge = false;
    public bool hasDodgedThisRound = false;
    private bool wasHitThisRound = false;

    [Header("Mode Selection")]
    [Tooltip("Options: 'default', 'closest', or 'ml'")]
    public string hapticMode = "default";

    [Header("Tutorial Mode Override")]
    public bool isTutorialMode = false; // lets you dodge whenever

    [Header("Auto Recentering")]
    public bool autoRecentering = true;

    [Header("Haptics distance scaling")]
    public float maxDistance = 10f; // distance where intensity = 0

    [HideInInspector] public Vector3 dodgeOffset = Vector3.zero;

    private ArduinoCommunicator arduino;
    private XRControls controls;
    private float roundStartTime;

    // ML policy stuff (used if hapticMode == "ml")
    private MLPolicyVector mlPolicy;
    private float mlUpdateTimer = 0f;
    private float mlUpdateInterval = 0.1f; // 5 Hz

    // double-tap dodge state
    private float lastLeftInputTime = -1f;
    private float lastRightInputTime = -1f;
    private float doubleTapThreshold = 0.25f; // sec
    private float dodgeCooldown = 0.6f;
    private float lastDodgeTime = -1f;
    private bool leftPressed = false;
    private bool rightPressed = false;

    void Awake()
    {
        controls = new XRControls();
    }

    void OnEnable()  { controls.Enable(); }
    void OnDisable() { controls.Disable(); }

    void Start()
    {
        centerOffset = transform.position;

        // try to find communicator in scene
        arduino = FindObjectOfType<ArduinoCommunicator>();

        // try to find ML policy in scene
        mlPolicy = FindObjectOfType<MLPolicyVector>();

        StartCoroutine(ContinuousMove());
    }

    IEnumerator ContinuousMove()
    {
        while (true)
        {
            if (isMoving)
                centerOffset += Vector3.forward * speed * Time.deltaTime;
            yield return null;
        }
    }

    void Update()
    {
        HandleJoystickDodge();

        // actually move the player in world
        transform.position = new Vector3(
            centerOffset.x + dodgeOffset.x,
            transform.position.y,
            centerOffset.z + dodgeOffset.z
        );

        // Haptics / UI update
        if (hapticMode == "ml")
        {
            mlUpdateTimer += Time.deltaTime;
            if (mlUpdateTimer >= mlUpdateInterval)
            {
                mlUpdateTimer = 0f;
                ApplyMLActionAndShowUI();
            }
        }
        else
        {
            CheckDistancesHeuristicAndShowUI();
        }
    }

    
    void HandleJoystickDodge()
    {
        if (!(canDodge || isTutorialMode) || hasDodgedThisRound) return;

        Vector2 input = controls.Player.RightStickDirection.ReadValue<Vector2>();
        float now = Time.time;

        // LEFT tap(s)
        if (input.x < -0.5f)
        {
            if (!leftPressed)
            {
                leftPressed = true;

                // Was this a double tap within threshold?
                if (now - lastLeftInputTime < doubleTapThreshold)
                {
                    // big left (-90)
                    CancelInvoke(nameof(PerformLeftSingleDodge));
                    DodgeAtAngle(-90f, 1f);
                    lastLeftInputTime = -1f;
                    lastDodgeTime = now;
                }
                else
                {
                    // maybe single tap; schedule check
                    lastLeftInputTime = now;
                    CancelInvoke(nameof(PerformLeftSingleDodge));
                    Invoke(nameof(PerformLeftSingleDodge), doubleTapThreshold + 0.05f);
                }
            }
        }
        else
        {
            leftPressed = false;
        }

        // RIGHT tap(s)
        if (input.x > 0.5f)
        {
            if (!rightPressed)
            {
                rightPressed = true;

                if (now - lastRightInputTime < doubleTapThreshold)
                {
                    // big right (+90)
                    CancelInvoke(nameof(PerformRightSingleDodge));
                    DodgeAtAngle(90f, 1f);
                    lastRightInputTime = -1f;
                    lastDodgeTime = now;
                }
                else
                {
                    // maybe single tap; schedule check
                    lastRightInputTime = now;
                    CancelInvoke(nameof(PerformRightSingleDodge));
                    Invoke(nameof(PerformRightSingleDodge), doubleTapThreshold + 0.05f);
                }
            }
        }
        else
        {
            rightPressed = false;
        }
    }

    void PerformLeftSingleDodge()
    {
        if (Time.time - lastLeftInputTime >= doubleTapThreshold)
        {
            // short left dodge (-30)
            DodgeAtAngle(-30f, smallDodgeMultiplier);
            lastDodgeTime = Time.time;
        }
    }

    void PerformRightSingleDodge()
    {
        if (Time.time - lastRightInputTime >= doubleTapThreshold)
        {
            // short right dodge (+30)
            DodgeAtAngle(30f, smallDodgeMultiplier);
            lastDodgeTime = Time.time;
        }
    }

    private void DodgeAtAngle(float angleDeg, float scale = 1f)
    {
        // cooldown so they can't spam
        if (Time.time - lastDodgeTime < dodgeCooldown) return;

        Vector3 dir = Quaternion.Euler(0, angleDeg, 0) * Vector3.forward;
        // NOTE: dir is mostly forward for +/-30, and sideways for +/-90. That's fine.
        dodgeOffset = dir.normalized * dodgeDistance * scale;

        hasDodgedThisRound = true;
        canDodge = false;

        float reactionTime = Time.time - roundStartTime;
        UIManager.Instance?.UpdateReactionTime(reactionTime);
    }

    // ========= ROUND / COLLISION MGMT =========
    public void NotifyHit()
    {
        wasHitThisRound = true;
    }

    public void StartRound()
    {
        // lock x at whatever it currently is
        centerOffset = new Vector3(transform.position.x, transform.position.y, centerOffset.z);

        dodgeOffset = Vector3.zero;
        hasDodgedThisRound = false;
        wasHitThisRound = false;
        canDodge = true;
        roundStartTime = Time.time;

        UIManager.Instance?.UpdateReactionTime("NA");
    }

    public IEnumerator EndRoundAndReset()
    {
        canDodge = false;
        dodgeOffset = Vector3.zero;

        if (wasHitThisRound)
        {
            isMoving = false;
            UIManager.Instance?.RegisterCollision();
            yield return new WaitForSeconds(2f);
            isMoving = true;
        }
    }

    public void StopMovement()
    {
        isMoving = false;
    }

    // ========= HAPTIC / UI (HEURISTICS) =========
    // This ALWAYS updates the on-screen text, even if Arduino is missing.
    void CheckDistancesHeuristicAndShowUI()
    {
        // Prepare local intensity outputs
        int leftI = 0;
        int nwI = 0;
        int neI = 0;
        int rightI = 0;

        // Guard against null trackers
        if (GameManager.Instance != null && GameManager.Instance.currentTrackedObstacles != null)
        {
            var tracked = GameManager.Instance.currentTrackedObstacles
                .Where(t => t.obstacle != null)
                .ToList();

            if (tracked.Count > 0)
            {
                if (hapticMode == "default")
                {
                    // each obstacle gives its own intensity
                    foreach (var t in tracked)
                    {
                        float d = Vector3.Distance(transform.position, t.obstacle.transform.position);
                        int intensity = Mathf.Clamp((int)(255 * (1f - (d / maxDistance))), 0, 255);

                        AssignLocalIntensity(t.angle, intensity, ref leftI, ref nwI, ref neI, ref rightI);
                    }
                }
                else if (hapticMode == "closest")
                {
                    // find closest obstacle, give it full; others scaled
                    var closest = tracked
                        .OrderBy(t => Vector3.Distance(transform.position, t.obstacle.transform.position))
                        .First();

                    foreach (var t in tracked)
                    {
                        float d = Vector3.Distance(transform.position, t.obstacle.transform.position);
                        int baseIntensity = Mathf.Clamp((int)(255 * (1f - (d / maxDistance))), 0, 255);
                        int finalIntensity = (t == closest) ? baseIntensity : (int)(baseIntensity * 0.3f);

                        AssignLocalIntensity(t.angle, finalIntensity, ref leftI, ref nwI, ref neI, ref rightI);
                    }
                }
            }
        }

        // push intensities to Arduino object IF it exists
        if (arduino != null)
        {
            arduino.intensityLeft  = leftI;
            arduino.intensityNW    = nwI;
            arduino.intensityNE    = neI;
            arduino.intensityRight = rightI;
        }

        // ALWAYS update the UI text so you can see it in play mode
        if (distanceText_Left)  distanceText_Left.text  = $"L: {leftI}";
        if (distanceText_NW)    distanceText_NW.text    = $"NW: {nwI}";
        if (distanceText_NE)    distanceText_NE.text    = $"NE: {neI}";
        if (distanceText_Right) distanceText_Right.text = $"R: {rightI}";
    }

    
void ApplyMLActionAndShowUI()
{
    int leftI = 0;
    int nwI = 0;
    int neI = 0;
    int rightI = 0;

    if (mlPolicy != null && mlPolicy.data != null && GameManager.Instance != null)
    {
        int stateIdx = GameManager.Instance.currentStateIndex;
        float nearestDist = GameManager.Instance.GetNearestObstacleDistance();

        if (stateIdx >= 0 && stateIdx < mlPolicy.data.policy_vector.Length)
{
    int action = mlPolicy.data.policy_vector[stateIdx];

    // Decode 8-bit integer into four 2-bit actuator levels (0–3)
    int a0 = (action >> 6) & 3; // Left  (-90)
    int a1 = (action >> 4) & 3; // NW    (-30)
    int a2 = (action >> 2) & 3; // NE    (+30)
    int a3 =  action        & 3; // Right (+90)

    float proximityFactor = 1.0f;

    leftI  = (int)(a0 * 85 * proximityFactor);
    nwI    = (int)(a1 * 85 * proximityFactor);
    neI    = (int)(a2 * 85 * proximityFactor);
    rightI = (int)(a3 * 85 * proximityFactor);

   
    if (GameManager.Instance != null && GameManager.Instance.currentTrackedObstacles != null)
    {
        var tracked = GameManager.Instance.currentTrackedObstacles
            .Where(t => t.obstacle != null)
            .ToList();

        bool hasLeft  = tracked.Any(t => Mathf.Abs(t.angle + 90f) < 1f);
        bool hasNW    = tracked.Any(t => Mathf.Abs(t.angle + 30f) < 1f);
        bool hasNE    = tracked.Any(t => Mathf.Abs(t.angle - 30f) < 1f);
        bool hasRight = tracked.Any(t => Mathf.Abs(t.angle - 90f) < 1f);

        if (!hasLeft)  leftI  = 0;
        if (!hasNW)    nwI    = 0;
        if (!hasNE)    neI    = 0;
        if (!hasRight) rightI = 0;
    }

    Debug.Log($"[ML ACTION] State {stateIdx} | Raw={action} | Decoded=({a0},{a1},{a2},{a3}) | Intensities=({leftI},{nwI},{neI},{rightI})");
}

    }

    if (arduino != null)
    {
        arduino.intensityLeft  = leftI;
        arduino.intensityNW    = nwI;
        arduino.intensityNE    = neI;
        arduino.intensityRight = rightI;
    }

    if (distanceText_Left)  distanceText_Left.text  = $"L: {leftI}";
    if (distanceText_NW)    distanceText_NW.text    = $"NW: {nwI}";
    if (distanceText_NE)    distanceText_NE.text    = $"NE: {neI}";
    if (distanceText_Right) distanceText_Right.text = $"R: {rightI}";
}



    
    void AssignLocalIntensity(float angleDeg, int intensity,
        ref int leftI, ref int nwI, ref int neI, ref int rightI)
    {
        int ang = Mathf.RoundToInt(angleDeg);
        if (ang == -90)      { leftI  = Mathf.Max(leftI, intensity); }
        else if (ang == -30) { nwI    = Mathf.Max(nwI, intensity);   }
        else if (ang == 30)  { neI    = Mathf.Max(neI, intensity);   }
        else if (ang == 90)  { rightI = Mathf.Max(rightI, intensity);}
    }
}
