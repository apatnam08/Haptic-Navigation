using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    public TMP_Text collisionText;
    public TMP_Text timerText;
    public TMP_Text reactionTimeText;
    private int collisionCount = 0;
    private float timer = 0f;
    private bool timing = false;


    public void UpdateReactionTime(float time)
	{
    	if (reactionTimeText != null)
        	reactionTimeText.text = $"Reaction Time: {time:F2} s";
	}

	public void UpdateReactionTime(string text)
	{
    	if (reactionTimeText != null)
        	reactionTimeText.text = $"Reaction Time: {text}";
	}


    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (timing)
        {
            timer += Time.deltaTime;
            UpdateTimerUI();
        }
    }

    public void StartTimer()
    {
        timer = 0f;
        timing = true;
    }

    public void StopTimer()
    {
        timing = false;
    }

    public void RegisterCollision()
    {
        collisionCount++;
        if (collisionText != null)
            collisionText.text = $"Collisions: {collisionCount}";
    }

    private void UpdateTimerUI()
    {
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(timer / 60f);
            int seconds = Mathf.FloorToInt(timer % 60f);
            timerText.text = $"Time: {minutes:00}:{seconds:00}";
        }
    }
}
