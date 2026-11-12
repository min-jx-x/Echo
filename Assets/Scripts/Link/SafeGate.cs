using UnityEngine;

// 금고 문. 평소에는 출구 앞을 막고 있다가 SafeLock 이 풀리면 열린다
// LinkedDoor 와 달리 짝이 없다 (한 번 열리면 계속 열려 있다)
public class SafeGate : MonoBehaviour
{
    private Collider2D gateCollider;
    private SpriteRenderer gateRenderer;

    private void Awake()
    {
        gateCollider = GetComponent<Collider2D>();
        gateRenderer = GetComponent<SpriteRenderer>();
    }

    public void Open()
    {
        gateCollider.enabled = false;

        Color color = gateRenderer.color;
        color.a = 0.2f;
        gateRenderer.color = color;
    }
}
