using UnityEngine;

// 소리 다리: 처음에는 없다가, 연결된 센서가 소리를 들으면 구덩이 위에 놓이는 다리
// IFloorSupport 라서 Pit 이 "발밑에 다리가 있다"고 보고 떨어뜨리지 않는다 (굳은 소리 발판과 같은 방식)
public class SensorBridge : MonoBehaviour, IFloorSupport
{
    public EchoSystem echo;
    public Color color = new Color(0.4f, 0.9f, 1f);
    public int requiredSignals = 1; // 센서 몇 개가 신호를 보내야 놓이는지 (스테이지 4 는 3개)

    private int signals;

    private bool placed;
    private Renderer[] parts;

    public bool IsSupporting { get { return placed; } }
    public int Signals { get { return signals; } }
    public bool IsPlaced { get { return placed; } }

    private void Awake()
    {
        parts = GetComponentsInChildren<MeshRenderer>();
        foreach (Renderer part in parts)
        {
            part.enabled = false; // 놓이기 전에는 보이지도 않고 윤곽도 안 생긴다
        }
    }

    // 센서 하나가 신호를 보낸다. 다 모이면 다리가 놓인다
    public void Place()
    {
        if (placed)
        {
            return;
        }
        signals++;
        if (signals < requiredSignals)
        {
            return;
        }
        placed = true;
        FirstPersonCamera.Shake(1.2f, 0.4f);
        ObjectiveList.Complete("bridge");
        foreach (Renderer part in parts)
        {
            part.enabled = true;
        }

        // 놓이는 순간: 다리 위치에서 소리가 퍼져서 다리와 주변이 보인다
        EchoRevealable revealable = GetComponent<EchoRevealable>();
        if (revealable != null)
        {
            revealable.Reveal(transform.position, color, 3f, 3f);
        }
        if (echo != null)
        {
            echo.Emit(transform.position, 36, 1f);
        }
    }

    private void Update()
    {
        // 놓인 뒤에는 2초마다 희미하게 깜빡여서 어둠 속에서도 다리 위치를 알 수 있다
        if (placed && Mathf.Repeat(Time.time, 2f) < Time.deltaTime)
        {
            EchoRevealable revealable = GetComponent<EchoRevealable>();
            if (revealable != null)
            {
                revealable.Reveal(transform.position, color, 3f, 1.2f, 0.45f);
            }
        }
    }
}
