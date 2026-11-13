using UnityEngine;

// 반전 연결된 문
// 켜짐(true) = 열림: 콜라이더를 꺼서 지나갈 수 있고, 문이 바닥으로 내려간다
// 꺼짐(false) = 닫힘: 콜라이더를 켜서 길을 막고, 문이 솟아오른다
public class LinkedDoor : LinkedObject
{
    private Collider2D doorCollider;
    private HeightAnimator doorHeight;

    private void Awake()
    {
        doorCollider = GetComponent<Collider2D>();
        doorHeight = GetComponent<HeightAnimator>();
    }

    protected override void ApplyState(bool on)
    {
        doorCollider.enabled = !on;
        doorHeight.SetRaised(!on, false);
    }
}
