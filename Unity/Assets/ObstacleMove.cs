using UnityEngine;

public class ObstacleMove : MonoBehaviour
{
    public float speed;
    private Vector3 moveDir;

    private float destroyX = 0f;
    private bool destroyXSet = false;

    private ScreenFlash screenFlash;

    public void Init(Vector3 dir, float spd)
    {
        moveDir = dir.normalized;
        speed = spd;
        screenFlash = FindObjectOfType<ScreenFlash>();
    }

    public void SetDestroyX(float x)
    {
        destroyX = x;
        destroyXSet = true;
    }

    void Update()
    {
        transform.position += moveDir * speed * Time.deltaTime;

        if (destroyXSet)
        {
            Vector3 toDestroyLine = new Vector3(destroyX, transform.position.y, transform.position.z) - transform.position;
            if (Vector3.Dot(moveDir, toDestroyLine) < 0f)
            {
                Destroy(gameObject);
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            PlayerMover player = other.GetComponent<PlayerMover>();
            if (player != null)
                player.NotifyHit();

            if (screenFlash != null)
                screenFlash.FlashRed();

            Destroy(gameObject);
        }
    }
}