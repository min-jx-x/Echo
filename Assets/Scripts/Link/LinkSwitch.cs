using UnityEngine;

// 플레이어가 E 키로 누르는 스위치
// 연결된 대상(target)의 상태를 뒤집는다. 대상의 짝은 반전 연결에 의해 반대로 바뀐다
public class LinkSwitch : MonoBehaviour, IInteractable
{
    public LinkedObject target; // 이 스위치가 조작하는 물체

    private SpriteRenderer switchRenderer;
    private Color baseColor;

    private void Awake()
    {
        switchRenderer = GetComponent<SpriteRenderer>();
        baseColor = switchRenderer.color;
    }

    private void Start()
    {
        if (target != null)
        {
            // 대상의 상태가 바뀔 때마다 스위치 색을 갱신하도록 이벤트에 등록
            target.onStateChanged += UpdateColor;
            UpdateColor(target.IsOn);
        }
    }

    private void OnDestroy()
    {
        if (target != null)
        {
            target.onStateChanged -= UpdateColor;
        }
    }

    public void Interact(PlayerController player)
    {
        if (target != null)
        {
            target.Toggle();
        }
    }

    // 대상이 켜져 있으면 밝게, 꺼져 있으면 어둡게
    private void UpdateColor(bool on)
    {
        switchRenderer.color = on ? baseColor : baseColor * 0.5f + new Color(0f, 0f, 0f, 0.5f);
    }
}
