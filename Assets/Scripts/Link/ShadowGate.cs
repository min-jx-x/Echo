using UnityEngine;

// 그림자 문: 자기 세계가 밝으면 닫히고, 어두우면 열린다
// 방 조명(LinkedLight)의 onStateChanged 이벤트를 받아서 동작한다
public class ShadowGate : MonoBehaviour
{
    public LinkedLight worldLight; // 이 문이 있는 세계의 조명

    private Collider2D gateCollider;
    private SpriteRenderer gateRenderer;
    private bool shouldBeClosed; // 닫혀야 하는 상태인지

    private void Awake()
    {
        gateCollider = GetComponent<Collider2D>();
        gateRenderer = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        if (worldLight != null)
        {
            worldLight.onStateChanged += OnLightChanged;
            OnLightChanged(worldLight.IsOn);
        }
    }

    private void OnDestroy()
    {
        if (worldLight != null)
        {
            worldLight.onStateChanged -= OnLightChanged;
        }
    }

    // 조명이 켜지면 닫혀야 하고, 꺼지면 바로 열린다
    private void OnLightChanged(bool lightOn)
    {
        shouldBeClosed = lightOn;

        if (!lightOn)
        {
            SetClosed(false);
        }
    }

    private void Update()
    {
        // 플레이어가 문 위에 서 있는 동안에는 닫지 않고 기다린다 (문에 끼이는 것 방지)
        if (shouldBeClosed && !gateCollider.enabled && !IsPlayerInside())
        {
            SetClosed(true);
        }
    }

    private bool IsPlayerInside()
    {
        Collider2D[] hits = Physics2D.OverlapBoxAll(transform.position, transform.lossyScale, 0f);
        foreach (Collider2D hit in hits)
        {
            if (hit.GetComponent<PlayerController>() != null)
            {
                return true;
            }
        }
        return false;
    }

    private void SetClosed(bool closed)
    {
        gateCollider.enabled = closed;

        Color color = gateRenderer.color;
        color.a = closed ? 1f : 0.2f;
        gateRenderer.color = color;
    }
}
