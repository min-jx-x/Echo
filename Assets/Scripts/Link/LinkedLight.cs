using UnityEngine;
using UnityEngine.Rendering.Universal;

// 반전 연결된 방 조명
// 켜짐(true) = 이 세계가 밝다 / 꺼짐(false) = 이 세계가 어둡다
// 짝(다른 세계의 조명)은 항상 반대 상태이므로, 한쪽이 밝으면 다른 쪽은 어둡다
public class LinkedLight : LinkedObject
{
    public Light2D roomLight;           // 방 전체를 비추는 조명
    public float brightIntensity = 1f;  // 켜졌을 때 밝기
    public float fadeSpeed = 4f;        // 밝기가 바뀌는 속도

    private float targetIntensity;      // 도달하려는 밝기

    protected override void ApplyState(bool on)
    {
        targetIntensity = on ? brightIntensity : 0f;
    }

    private void Update()
    {
        // 한 번에 바뀌지 않고 목표 밝기까지 부드럽게 변한다
        roomLight.intensity = Mathf.MoveTowards(roomLight.intensity, targetIntensity, fadeSpeed * Time.deltaTime);
    }
}
