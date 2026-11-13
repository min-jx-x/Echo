using UnityEngine;

// 발판: 플레이어가 올라가 있는 동안에만 대상을 pressedState 로 만든다
// 내려오면 반대 상태로 돌아간다 (스위치와 달리 "계속 서 있어야" 유지된다)
// 대상은 다른 세계에 있어도 된다 (교차 실체화)
public class PressurePlate : MonoBehaviour
{
    public LinkedObject target;         // 발판이 조종하는 물체
    public bool pressedState = true;    // 밟고 있을 때 대상의 상태

    private SpriteRenderer plateRenderer;
    private Color baseColor;
    private int count; // 발판 위에 있는 플레이어 수

    private void Awake()
    {
        plateRenderer = GetComponent<SpriteRenderer>();
        baseColor = plateRenderer.color;
        UpdateColor();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<PlayerController>() == null)
        {
            return;
        }

        count++;
        if (count == 1 && target != null)
        {
            target.SetState(pressedState);
        }
        UpdateColor();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponent<PlayerController>() == null)
        {
            return;
        }

        count = Mathf.Max(0, count - 1);
        if (count == 0 && target != null)
        {
            target.SetState(!pressedState);
        }
        UpdateColor();
    }

    // 눌려 있으면 밝게, 아니면 어둡게
    private void UpdateColor()
    {
        plateRenderer.color = count > 0 ? baseColor : baseColor * 0.55f + new Color(0f, 0f, 0f, 0.45f);
    }
}
