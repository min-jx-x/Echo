using UnityEngine;

// 반전 연결된 문
// 켜짐(true) = 열림: 콜라이더를 꺼서 지나갈 수 있고 반투명하게 보인다
// 꺼짐(false) = 닫힘: 콜라이더를 켜서 길을 막는다
public class LinkedDoor : LinkedObject
{
    private Collider2D doorCollider;
    private SpriteRenderer doorRenderer;

    private void Awake()
    {
        doorCollider = GetComponent<Collider2D>();
        doorRenderer = GetComponent<SpriteRenderer>();
    }

    protected override void ApplyState(bool on)
    {
        doorCollider.enabled = !on;

        Color color = doorRenderer.color;
        color.a = on ? 0.2f : 1f;
        doorRenderer.color = color;
    }
}
