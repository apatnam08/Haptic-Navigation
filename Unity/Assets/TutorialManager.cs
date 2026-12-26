using UnityEngine;
using TMPro;
using System.Collections;

public class TutorialManager : MonoBehaviour
{
    [Header("References")]
    public GameObject obstaclePrefab;
    public Transform player;
    public PlayerMover playerMover;
    public TMP_Text instructionText;
    public GameObject macularOverlay;

    [Header("Internal State")]
    private bool waitingForObstacle = false;
    private bool obstacleHit = false;
    private bool obstacleDodged = false;

    
    void Start()
    {
        playerMover.isMoving = true;
        StartCoroutine(RunTutorial());
    }

    IEnumerator RunTutorial()
    {
        // Introduction
        instructionText.text = "Tutorial\n(Press 'A' to Skip)";
        yield return new WaitForSeconds(3f);

        instructionText.text = "Currently you are walking in this environment.";
        yield return new WaitForSeconds(3f);

        // Step 1: Fake Collision
        instructionText.text = "You will now be faced with an obstacle in your path.";
        yield return new WaitForSeconds(5f);

        yield return SpawnAndFakeCollision();

        instructionText.text = "Oh no! You collided.\nNext let’s add dodging.";
        yield return new WaitForSeconds(5f);

        playerMover.isTutorialMode = true;

        // Step 2
        instructionText.text = "Avoid obstacles by moving in the direction of your joystick\n(Left, Front-Left, Front-Right, Right).";
        yield return new WaitForSeconds(5f);

        bool dodgedCorrectly = false;
        while (!dodgedCorrectly)
        {
            instructionText.text = "Try with this obstacle.\nMove your joystick.";
            yield return SpawnAndWaitForDodge(-30f);

            if (obstacleHit)
            {
                instructionText.text = "Try Again";
                yield return new WaitForSeconds(2f);
            }
            else if (obstacleDodged)
            {
                instructionText.text = "Congrats!";
                yield return new WaitForSeconds(3f);
                dodgedCorrectly = true;
            }
        }

        // Step 2b: Second Obstacle
        instructionText.text = "Try dodging again with limited vision.\nVibrations will tell you the location of obstacles";
        yield return new WaitForSeconds(4f);

        // Activate macular overlay
        if (macularOverlay != null)
        {
            macularOverlay.SetActive(true);
            Material mat = macularOverlay.GetComponent<Renderer>().material;
            StartCoroutine(FadeInOverlay(mat, 1f));
        }

        yield return new WaitForSeconds(2f);

        bool dodgedSecond = false;
        while (!dodgedSecond)
        {
            instructionText.text = "Stay alert — another obstacle is coming!";
            yield return SpawnAndWaitForDodgeSetup();

            if (obstacleHit)
            {
		macularOverlay.SetActive(false);                
		instructionText.text = "Try again";
		yield return new WaitForSeconds(1f);
		macularOverlay.SetActive(true);
		Material mat = macularOverlay.GetComponent<Renderer>().material;
            	StartCoroutine(FadeInOverlay(mat, 1f));
		yield return new WaitForSeconds(1f);
                yield return playerMover.EndRoundAndReset();
                yield return new WaitForSeconds(2f);
            }
            else if (obstacleDodged)
            {
		macularOverlay.SetActive(false); 
                instructionText.text = "Nice! You adapted well to limited visibility.";
                yield return new WaitForSeconds(3f);
                dodgedSecond = true;
            }
        }

        // Step 3: Completion
        instructionText.text = "Walk to the end to finish.";
        yield return new WaitUntil(() => player.position.z > 40f);

        playerMover.StopMovement();
        instructionText.text = "Tutorial Complete!\nClick the 'A' button to start the simulation.";
    }

    
    IEnumerator SpawnAndFakeCollision()
    {
        obstacleHit = false;
        obstacleDodged = false;
        waitingForObstacle = true;

        Vector3 spawnPos = player.position + Vector3.forward * 10f;
        GameObject obj = Instantiate(obstaclePrefab, spawnPos, Quaternion.identity);
        float targetZ = spawnPos.z;

        // Wait until player reaches obstacle
        while (player.position.z < targetZ - 1)
            yield return null;

        obstacleHit = true;
        Destroy(obj);
        waitingForObstacle = false;
    }

    IEnumerator SpawnAndWaitForDodgeSetup()
    {
    
        yield return new WaitForSeconds(0.1f);
        playerMover.StartRound();

        yield return SpawnAndWaitForDodge(30f);
    }

    IEnumerator SpawnAndWaitForDodge(float ang)
    {
        obstacleHit = false;
        obstacleDodged = false;
        waitingForObstacle = true;
	playerMover.hasDodgedThisRound = false;
	playerMover.dodgeOffset = Vector3.zero;
        float angle = ang; // front-left
        float obstacleSpeed = 3f; // slower for tutorial
        float timeToIntercept = 3f;

        Vector3 playerPos = player.position;
        Vector3 futurePlayerPos = playerPos + Vector3.forward * playerMover.speed * timeToIntercept;

       
        Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
        Vector3 spawnOffset = dir.normalized * obstacleSpeed * timeToIntercept;
        Vector3 spawnPos = futurePlayerPos + spawnOffset;

        GameObject obj = Instantiate(obstaclePrefab, spawnPos, Quaternion.identity);

        
        ObstacleMove move = obj.GetComponent<ObstacleMove>();
        if (move == null) move = obj.AddComponent<ObstacleMove>();

        Vector3 moveDirection = (futurePlayerPos - spawnPos).normalized;
        move.Init(moveDirection, obstacleSpeed);

        float targetZ = futurePlayerPos.z;
        float startX = player.position.x;

        
        while (player.position.z < targetZ - 1)
            yield return null;

        
        if (Mathf.Abs(player.position.x - startX) > 0.5f)
        {
            obstacleDodged = true;

            // Reset to center line (snap back)
            playerMover.centerOffset = new Vector3(0, playerMover.centerOffset.y, playerMover.centerOffset.z);
            playerMover.dodgeOffset = Vector3.zero;
        }
        else
        {
            obstacleHit = true;
        }

        Destroy(obj);
        waitingForObstacle = false;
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
}
