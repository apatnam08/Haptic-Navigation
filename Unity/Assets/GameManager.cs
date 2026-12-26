using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public GameObject obstaclePrefab;
    public Transform player;
    public PlayerMover playerMover;
    public GameObject start;
    public GameObject go;
    public GameObject macularOverlay;

   
    // ML State Tracking
    [HideInInspector] public int currentStateIndex = 0;
    private float updateInterval = 0.2f; // 5 FPS
    private float lastUpdateTime = 0f;
    

    public class TrackedObstacle
    {
        public float angle;
        public GameObject obstacle;
    }

    public List<TrackedObstacle> currentTrackedObstacles = new List<TrackedObstacle>();

    private float[] possibleAngles = { -90f, -30f, 30f, 90f };
    private int roundNumber = 0;

    private void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        StartCoroutine(ObstacleRoundLoop());
    }

    // Update state every 0.2 s for ML mode
    void Update()
    {
        if (Time.time - lastUpdateTime >= updateInterval)
        {
            lastUpdateTime = Time.time;
            currentStateIndex = ComputeCurrentState();
        }
    }
 

    IEnumerator ObstacleRoundLoop()
    {
        playerMover.StopMovement();

        yield return new WaitForSeconds(5f);
        start.SetActive(false);
        go.SetActive(true);

        if (macularOverlay != null)
        {
            macularOverlay.SetActive(true);
            Material mat = macularOverlay.GetComponent<Renderer>().material;
            StartCoroutine(FadeInOverlay(mat, 1.5f));
        }

        playerMover.isMoving = true;
        UIManager.Instance.StartTimer();

        while (roundNumber < 7)
        {
            yield return new WaitForSeconds(3f);
            roundNumber++;

            List<TrackedObstacle> obstacles = new List<TrackedObstacle>();
            Vector3 playerPos = player.position;

            List<float> angles = new List<float>(possibleAngles);
            int obstacleCount = Mathf.Clamp(roundNumber, 1, 3);

            for (int i = 0; i < obstacleCount; i++)
            {
                int index = Random.Range(0, angles.Count);
                float angle = angles[index];
                angles.RemoveAt(index);

                float obstacleSpeed = Random.Range(3f, 7f);
                GameObject obs = SpawnObstacleAtAngle(playerPos, angle, obstacleSpeed);
                obstacles.Add(new TrackedObstacle { angle = angle, obstacle = obs });
            }

            currentTrackedObstacles = obstacles;

            playerMover.StartRound();

            while (obstacles.Exists(o => o.obstacle != null))
                yield return null;

            yield return StartCoroutine(playerMover.EndRoundAndReset());
        }

        yield return new WaitForSeconds(2f);
        playerMover.StopMovement();
        UIManager.Instance.StopTimer();
        Debug.Log("Max rounds reached. Game over.");
    }

    GameObject SpawnObstacleAtAngle(Vector3 playerPos, float angle, float obstacleSpeed)
    {
        float playerSpeed = playerMover.speed;
        float timeToIntercept = 3f;

        Vector3 futurePlayerPos = playerPos + Vector3.forward * playerSpeed * timeToIntercept;
        Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
        Vector3 spawnOffset = dir.normalized * obstacleSpeed * timeToIntercept;
        Vector3 spawnPos = futurePlayerPos + spawnOffset;

        GameObject obs = Instantiate(obstaclePrefab, spawnPos, Quaternion.identity);
        ObstacleMove move = obs.GetComponent<ObstacleMove>();
        Vector3 moveDirection = (futurePlayerPos - spawnPos).normalized;

        move.Init(moveDirection, obstacleSpeed);
        move.SetDestroyX(0f);

        return obs;
    }

 
    //Encode current environment into ML state index
    int ComputeCurrentState()
    {
        if (currentTrackedObstacles == null || currentTrackedObstacles.Count == 0)
            return 0;

        float[] thresholds = { 3.0f, 6.0f, 8.50f }; // adjust to your training bins
        int[] sectorLevels = new int[4];           // L, NW, NE, R

        foreach (var t in currentTrackedObstacles)
        {
            if (t.obstacle == null) continue;
            float d = Vector3.Distance(player.position, t.obstacle.transform.position);
            int level = 0;
            if (d < thresholds[0]) level = 3;
            else if (d < thresholds[1]) level = 2;
            else if (d < thresholds[2]) level = 1;
            else level = 0;

            int idx = AngleToIndex(t.angle);
            if (idx >= 0)
                sectorLevels[idx] = Mathf.Max(sectorLevels[idx], level);
        }

        // Encode (L,NW,NE,R) → one integer (base-4)
        int stateIndex =
            sectorLevels[0] * 64 +  // 4³
            sectorLevels[1] * 16 +  // 4²
            sectorLevels[2] * 4 +   // 4¹
            sectorLevels[3];        // 4⁰

        return stateIndex;
    }

    int AngleToIndex(float angle)
    {
        switch (Mathf.RoundToInt(angle))
        {
            case -90: return 0; // Left
            case -30: return 1; // NW
            case 30:  return 2; // NE
            case 90:  return 3; // Right
            default:  return -1;
        }
    }

    IEnumerator FadeInOverlay(Material mat, float duration)
    {
        Color baseColor = mat.color;
        float startAlpha = 0f;
        float endAlpha = baseColor.a;

        baseColor.a = startAlpha;
        mat.color = baseColor;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            baseColor.a = Mathf.Lerp(startAlpha, endAlpha, elapsed / duration);
            mat.color = baseColor;
            yield return null;
        }

        baseColor.a = endAlpha;
        mat.color = baseColor;
    }

 
    //shows mode, state, actuator signals
    void OnGUI()
    {
        if (playerMover == null) return;

        string mode = playerMover.hapticMode;
        GUI.color = Color.white;
        GUI.Label(new Rect(15, 15, 400, 25), $"Mode: {mode}");
        GUI.Label(new Rect(15, 35, 400, 25), $"State Index: {currentStateIndex}");

        var a = FindObjectOfType<ArduinoCommunicator>();
        if (a != null)
        {
            GUI.Label(new Rect(15, 55, 600, 25),
                $"L:{a.intensityLeft} | NW:{a.intensityNW} | NE:{a.intensityNE} | R:{a.intensityRight}");
        }
    }
public float GetNearestObstacleDistance()
{
    if (currentTrackedObstacles == null || currentTrackedObstacles.Count == 0)
        return Mathf.Infinity;

    float minDist = Mathf.Infinity;
    foreach (var t in currentTrackedObstacles)
    {
        if (t.obstacle == null) continue;
        float d = Vector3.Distance(transform.position, t.obstacle.transform.position);
        if (d < minDist) minDist = d;
    }
    return minDist;
}

}
