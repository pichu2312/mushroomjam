using UnityEngine;

public class scr_specialTerrain : MonoBehaviour
{
    Vector3 basePosition;

    public enum Type
    {
        Sign,
        Spring
    }

    [SerializeField] private Type type;
    [SerializeField] private float signSinkAmount = 0.2f;

    private bool playerOnSign;
    private Rigidbody2D rigidbody2D;

    void Awake()
    {
        basePosition = transform.position;
        rigidbody2D = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        if (type != Type.Sign) return;

        Vector2 targetPosition = playerOnSign
            ? (Vector2)(basePosition - Vector3.up * signSinkAmount)
            : (Vector2)basePosition;

        Vector2 newPosition = Vector2.Lerp(
            rigidbody2D.position,
            targetPosition,
            Time.fixedDeltaTime * 10f
        );

        rigidbody2D.MovePosition(newPosition);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        if (type != Type.Sign) return;

        if (!collision.gameObject.CompareTag("Player")) return;

        if (collision.contacts[0].normal.y < -0.5f)
        {
            playerOnSign = true;
        }
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        if (type != Type.Sign) return;

        if (!collision.gameObject.CompareTag("Player")) return;

        playerOnSign = false;
    }
}
