using UnityEngine;

// 아이템처럼 제자리에서 천천히 돌면서 위아래로 살짝 떠다니는 연출 (데이터 조각 SSD)
// 이 오브젝트(회전 중심)만 움직이고, 판정(부모의 2D 트리거)은 그대로다
public class ModelSpinner : MonoBehaviour
{
    public float degreesPerSecond = 120f; // 3초에 한 바퀴
    public float bobHeight = 0.05f;       // 위아래로 움직이는 폭
    public float bobSpeed = 1.5f;

    private Vector3 basePosition;
    private float phase;

    private void Start()
    {
        basePosition = transform.localPosition;
        phase = Random.Range(0f, Mathf.PI * 2f); // 여러 개가 똑같이 움직이지 않게
    }

    private void Update()
    {
        // 이 게임의 위쪽은 -Z → Z 축을 중심으로 돈다
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
        float bob = Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight;
        transform.localPosition = basePosition + new Vector3(0f, 0f, -bob);
    }
}
