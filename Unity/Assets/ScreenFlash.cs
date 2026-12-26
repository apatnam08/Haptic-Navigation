using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class ScreenFlash : MonoBehaviour
{
    public GameObject redFlashQuad;
    public float flashDuration = 0.3f;

    private Coroutine flashCoroutine;

    void Awake()
    {
        if (redFlashQuad != null)
            redFlashQuad.SetActive(false);
    }

    public void FlashRed()
    {
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        redFlashQuad.SetActive(true);
        yield return new WaitForSeconds(flashDuration);
        redFlashQuad.SetActive(false);
    }
}
