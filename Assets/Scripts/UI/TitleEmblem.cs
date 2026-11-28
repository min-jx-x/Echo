using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 타이틀 엠블럼 (제미나이로 만든 동심원 물결 이미지): 아주 천천히 돌고, 손뼉 파동처럼 은은하게 숨 쉰다
public class TitleEmblem : MonoBehaviour
{
    public float spinSpeed = 3f;      // 초당 회전 각도
    public float pulseSpeed = 0.8f;
    public float pulseAmount = 0.03f;

    private Image image;
    private Color baseColor;
    private bool bursting;

    // 타이틀에서 Enter: 손뼉 파동처럼 한 번 크게 퍼지며 사라진다 (제목 판이 꺼져도 보이게 캔버스 맨 뒤로 옮긴다)
    public void Burst()
    {
        if (bursting) return;
        bursting = true;
        Transform canvas = transform.parent != null ? transform.parent.parent : null;
        if (canvas != null)
        {
            transform.SetParent(canvas, true);
            transform.SetSiblingIndex(0); // 스토리 글자보다 뒤에
        }
        StartCoroutine(BurstRoutine());
    }

    private IEnumerator BurstRoutine()
    {
        Vector3 startScale = transform.localScale;
        float startAlpha = image != null ? image.color.a : 1f;
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            float k = t / 1.1f;
            float ease = 1f - (1f - k) * (1f - k) * (1f - k); // 처음엔 확, 끝은 천천히
            transform.localScale = startScale * (1f + 1.8f * ease);
            transform.Rotate(0f, 0f, -90f * (1f - k) * Time.deltaTime);
            if (image != null)
            {
                Color c = baseColor;
                c.a = Mathf.Lerp(Mathf.Min(1f, startAlpha * 2.2f), 0f, ease); // 순간 밝아졌다가 퍼지며 사라진다
                image.color = c;
            }
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private void Start()
    {
        image = GetComponent<Image>();
        if (image != null) baseColor = image.color;
    }

    private void Update()
    {
        if (bursting) return;
        transform.Rotate(0f, 0f, -spinSpeed * Time.deltaTime);
        float wave = Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f);
        transform.localScale = Vector3.one * (1f + pulseAmount * wave);
        if (image != null)
        {
            Color c = baseColor;
            c.a = baseColor.a * (0.8f + 0.2f * wave);
            image.color = c;
        }
    }
}
