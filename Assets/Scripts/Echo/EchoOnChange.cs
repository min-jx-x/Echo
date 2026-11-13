using UnityEngine;

// 반전 연결 물체에 붙이는 "소리 나는 장치"
// 상태가 바뀌면(예: 반대편 세계에서 스위치를 눌러 이 문이 열리면) 자기 위치에서 작은 음파를 낸다
// → 캄캄한 세계에서도 "방금 무엇이, 어디서 바뀌었는지" 알 수 있다
public class EchoOnChange : MonoBehaviour
{
    public EchoSystem echo;         // 이 물체가 있는 세계의 에코 시스템
    public int rayCount = 24;
    public float lifetime = 0.8f;

    private LinkedObject linkedObject;

    private void Start()
    {
        linkedObject = GetComponent<LinkedObject>();
        if (linkedObject != null)
        {
            linkedObject.onStateChanged += OnStateChanged;
        }
    }

    private void OnDestroy()
    {
        if (linkedObject != null)
        {
            linkedObject.onStateChanged -= OnStateChanged;
        }
    }

    private void OnStateChanged(bool on)
    {
        // 씬 시작 때 초기 상태를 정하는 호출에서는 소리를 내지 않는다
        if (echo == null || Time.timeSinceLevelLoad < 0.2f)
        {
            return;
        }

        echo.Emit(transform.position, rayCount, lifetime);
    }
}
