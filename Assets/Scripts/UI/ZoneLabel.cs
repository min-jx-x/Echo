using UnityEngine;
using UnityEngine.UI;

// 종합 맵: 지금 있는 구역 이름을 왼쪽 위에 작게 보여 준다 (가운데 통로 x -1.4 ~ 1.4, 남북 경계 y 5.5)
public class ZoneLabel : MonoBehaviour
{
    public Text label;
    private PlayerController player;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
    }

    private void Update()
    {
        if (label == null || player == null)
        {
            return;
        }
        Vector2 p = player.transform.position;
        string text;
        if (Mathf.Abs(p.x) <= 1.4f) text = "통로";
        else if (p.y < 5.5f) text = p.x < 0f ? "A · 굳은 소리" : "B · 꺾이는 소리";
        else text = p.x < 0f ? "C · 발 구르기" : "D · 손가락 튕기기";
        if (label.text != text) label.text = text;
    }
}
