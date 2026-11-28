using UnityEngine;

// 음향 센서: 반사판에서 꺾여 온 손뼉 소리에 맞으면 작동해서 연결된 문을 연다
//  requiredReflections : 반사판을 몇 번 연속으로 거쳐야 하는지 (2 = 반사판 두 개를 차례로)
//  holdTime            : 문이 열려 있는 시간 (0 이면 계속 열림). 시간이 지나면 다시 닫히고 센서도 초기화
public class SoundSensor : MonoBehaviour, ISoundReceiver
{
    public SafeGate[] gates;
    public SensorBridge[] bridges = new SensorBridge[0]; // 작동하면 놓을 다리들
    public EchoSystem echo;
    public int requiredReflections = 1;
    public bool requireStrong = true;
    public float holdTime = 0f;
    public Color activeColor = new Color(0.4f, 1f, 0.55f);
    public string activateMessage = "";  // 작동했을 때 문구 (비어 있으면 기본 문구)
    public AudioClip activateClip;       // 정답 효과음 (잠금 해제음)
    public string objectiveKey = "";     // 작동하면 할 일 목록에서 끝낼 단계

    // 주파수 잠금 (스테이지 4): 정해진 주파수의 손뼉에만 반응한다. 센서 색 = 주파수 색 (주황 저음, 파랑 중음, 흰색 고음)
    public bool requireFrequency = false;
    public SoundFrequency requiredFrequency = SoundFrequency.Mid;
    private float nextHintTime;

    // 위치 알림: 작동 전에는 일정 간격으로 스스로 희미하게 깜빡이고 낮게 삑 울린다 (처음 보는 사람이 센서를 찾을 수 있게)
    public float beaconInterval = 2.5f;
    public AudioClip beaconClip;
    public bool pillar = false;          // 멀리서도 보이는 세로 빛기둥 (스테이지 4: 골짜기 건너편 표적)
    public float caseRadius = 0f;        // > 0 이면 깜빡일 때 주변(유리장, 칸막이)도 원래 색으로 보인다
    private LineRenderer pillarLine;
    private MaterialPropertyBlock pillarBlock;
    private float nextBeaconTime;
    private EchoRevealable revealable;

    private bool activated;
    public bool IsActivated { get { return activated; } }
    private float closeTime;
    private Color idleColor;
    private Tint tint;

    private void Awake()
    {
        tint = GetComponent<Tint>();
        if (tint != null) idleColor = tint.Color;
        nextBeaconTime = Time.time + 1f;
    }

    private void Start()
    {
        revealable = GetComponent<EchoRevealable>(); // 빌더가 마지막에 붙이므로 Awake 가 아니라 Start 에서 찾는다
        if (pillar && echo != null && echo.beamMaterial != null)
        {
            GameObject pillarObject = new GameObject("Sensor Pillar");
            pillarObject.transform.SetParent(transform, false);
            pillarLine = pillarObject.AddComponent<LineRenderer>();
            pillarLine.sharedMaterial = echo.beamMaterial;
            pillarLine.useWorldSpace = true;
            pillarLine.positionCount = 2;
            Vector3 p = transform.position;
            pillarLine.SetPosition(0, new Vector3(p.x, p.y, 0f));
            pillarLine.SetPosition(1, new Vector3(p.x, p.y, -2.2f)); // 바닥 → 천장
            pillarLine.widthMultiplier = 0.02f; // 얇게 (선이 많아 어지럽다는 피드백)
            pillarLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pillarLine.receiveShadows = false;
            pillarBlock = new MaterialPropertyBlock();
        }
    }

    private void UpdatePillar()
    {
        if (pillarLine == null)
        {
            return;
        }
        // 작동 전: 센서 색으로 숨 쉬듯 / 작동 후: 초록으로 고정
        Color c = activated ? activeColor : idleColor;
        c.a = activated ? 0.6f : 0.25f + 0.25f * Mathf.Sin(Time.time * 2.5f);
        pillarBlock.SetColor("_BaseColor", c);
        pillarLine.SetPropertyBlock(pillarBlock);
    }

    private void Beacon()
    {
        if (activated || Time.time < nextBeaconTime)
        {
            return;
        }
        nextBeaconTime = Time.time + beaconInterval;
        if (caseRadius > 0f && echo != null)
        {
            echo.Flash(transform.position, caseRadius, idleColor, 1.6f, 0.6f, true); // 센서를 감싼 유리장/칸막이까지
        }
        if (revealable != null)
        {
            revealable.Reveal(transform.position, idleColor, 1f, 1.2f, caseRadius > 0f ? 0.8f : 0.45f);
        }
        if (beaconClip != null)
        {
            AudioSource.PlayClipAtPoint(beaconClip, transform.position, 0.5f);
        }
    }

    public void OnSoundHit(SoundHit hit)
    {
        if (activated || (requireStrong && !hit.strong) || hit.reflections < requiredReflections)
        {
            return;
        }
        if (requireFrequency && hit.frequency != requiredFrequency)
        {
            // 틀린 주파수: 어떤 소리가 필요한지 알려 준다 (너무 자주 뜨지 않게 2초 간격)
            if (GameManager.instance != null && Time.time >= nextHintTime)
            {
                nextHintTime = Time.time + 2f;
                string[] names = { "발 구르기 (1번, 주황)", "손뼉 (2번, 파랑)", "손가락 튕기기 (3번, 흰색)" };
                GameManager.instance.ShowNotice("이 센서는 " + names[(int)requiredFrequency] + "에만 반응한다", idleColor);
            }
            return;
        }

        activated = true;
        closeTime = Time.time + holdTime;
        if (tint != null) tint.Color = activeColor;

        // 정답 연출: 화면 흔들림 + 잠금 해제음 + 센서에서 문/다리까지 빛이 흘러간다
        FirstPersonCamera.Shake(0.8f, 0.3f);
        ObjectiveList.Complete(objectiveKey);
        Sfx.Play(activateClip);
        Material lineMaterial = echo != null ? echo.beamMaterial : null;
        if (echo != null) echo.Flash(transform.position, 1.5f, activeColor, 1.5f);

        foreach (SafeGate gate in gates)
        {
            gate.Open();
            SignalLine.Send(transform.position, gate.transform.position, lineMaterial, activeColor, echo); // 도착하면 문 쪽에서 소리가 퍼진다
        }
        string progress = "";
        foreach (SensorBridge bridge in bridges)
        {
            bridge.Place();
            SignalLine.Send(transform.position, bridge.transform.position, lineMaterial, activeColor, echo);
            if (bridge.requiredSignals > 1)
            {
                progress = bridge.IsPlaced ? "  ·  다리 완성!" : "  ·  다리 신호 " + bridge.Signals + " / " + bridge.requiredSignals;
            }
        }

        if (GameManager.instance != null)
        {
            string message = activateMessage != "" ? activateMessage
                : holdTime > 0f ? "센서 작동: 문이 " + holdTime.ToString("0") + "초 동안 열린다" : "센서 작동: 어딘가의 문이 열렸다";
            GameManager.instance.ShowNotice(message + progress, activeColor);
        }
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.2f, 0.5f);
    }

    private void Update()
    {
        UpdatePillar();
        Beacon();
        if (!activated || holdTime <= 0f || Time.time < closeTime)
        {
            return;
        }

        // 시간이 다 됐다: 문을 다시 닫고 센서를 초기화
        activated = false;
        if (tint != null) tint.Color = idleColor;
        foreach (SafeGate gate in gates)
        {
            gate.Close();
            if (echo != null) echo.Emit(gate.transform.position, 24, 0.8f); // 문이 닫히는 소리
        }
        if (GameManager.instance != null) GameManager.instance.ShowNotice("문이 다시 닫혔다");
    }
}
