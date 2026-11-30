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
    public float maxHearDistance = 0f; // > 0 이면 플레이어가 이 거리 안에서 낸 소리(직접 친 소리)만 듣는다
    public Rect hearArea;              // 넓이가 있으면 플레이어가 이 영역(같은 구역) 안에서 낸 소리만 듣는다 (다른 방에서 열리던 문제)
                                       // 거리 제한은 대각선 자리에서 안 열리는 문제가 있어서, 종합 맵 C 는 구역 영역으로 판단한다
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
    private PlayerController hearPlayer;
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
        if (activated || (requireStrong && !hit.strong))
        {
            return;
        }
        if ((maxHearDistance > 0f || hearArea.width > 0f) && !hit.viaReflector)
        {
            if (hearPlayer == null) hearPlayer = FindAnyObjectByType<PlayerController>();
            if (hearPlayer != null)
            {
                Vector2 pp = hearPlayer.transform.position;
                if (maxHearDistance > 0f && Vector2.Distance(pp, transform.position) > maxHearDistance) return; // 멀리서 친 소리는 약하다
                if (hearArea.width > 0f && !hearArea.Contains(pp)) return; // 다른 구역에서 낸 소리
            }
        }
        if (hit.reflections < requiredReflections)
        {
            // 반사판에서 꺾여 왔는데 거친 수가 모자라다: 몇 개를 거쳐야 하는지 알려 준다 (직접 친 손뼉에는 말하지 않는다)
            if (hit.viaReflector && Time.time >= nextHintTime)
            {
                nextHintTime = Time.time + 2f;
                WorldTag.Show(transform, "센서", "신호 약함. 꺾인 횟수 " + hit.reflections + " / " + requiredReflections, idleColor);
            }
            return;
        }
        if (requireFrequency && hit.frequency != requiredFrequency)
        {
            // 틀린 주파수: 어떤 소리가 필요한지 알려 준다 (너무 자주 뜨지 않게 2초 간격)
            if (Time.time >= nextHintTime)
            {
                nextHintTime = Time.time + 2f;
                WorldTag.Show(transform, "센서", "반응 없음. 센서 색과 다른 소리다", idleColor);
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

        {
            string message = activateMessage != "" ? activateMessage
                : holdTime > 0f ? "센서 작동: 문이 " + holdTime.ToString("0") + "초 동안 열린다" : "센서 작동: 어딘가의 문이 열렸다";
            if (GameManager.instance != null) GameManager.instance.ShowNotice(message + progress, activeColor); // 결과는 다른 곳(다리, 문)에서 생기므로 가운데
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
        bool anyClosed = false;
        foreach (SafeGate gate in gates)
        {
            if (!gate.Close()) continue; // 안쪽에 들어가 있으면 닫히지 않는다 (갇히지 않게)
            anyClosed = true;
            if (echo != null) echo.Emit(gate.transform.position, 24, 0.8f); // 문이 닫히는 소리
        }
        // 실제로 닫혔을 때만 알린다 (열려 있는데 "닫혔다"고 뜨면 헷갈린다)
        if (anyClosed && GameManager.instance != null) GameManager.instance.ShowNotice("문이 다시 닫혔다 · 센서를 다시 울리면 열린다");
    }
}
