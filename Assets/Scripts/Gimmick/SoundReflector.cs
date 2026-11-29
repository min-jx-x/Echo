using UnityEngine;

// 회전 반사판: E 로 45도씩 돌릴 수 있는 얇은 판
// 소리 줄기는 이 판에 부딪히면 입사각 = 반사각으로 꺾인다 (EchoSystem 의 Vector2.Reflect)
// 판의 2D 콜라이더가 함께 돌아가므로, 돌린 각도에 따라 소리가 꺾이는 방향이 바뀐다
// 이 판에서 꺾인 소리만 센서(SoundSensor)를 작동시킬 수 있다
public class SoundReflector : MonoBehaviour, IInteractable
{
    public float angle = 135f;      // 지금 각도 (바닥 평면 위에서, 도 단위)
    public float step = 45f;        // E 한 번에 돌아가는 각도
    public float turnSpeed = 360f;  // 돌아가는 애니메이션 속도 (초당 각도)
    public AudioClip turnClip;      // 돌리는 소리 (AI 효과음)
    [HideInInspector] public float lastBeamTime = -999f; // 한 번의 손뼉에 빛줄기가 여러 개 생기지 않게

    // 친절 기능
    //  - 돌리고 나면 "소리가 previewIncoming 방향에서 들어온다면 어디로 꺾일지" 빛줄기로 미리 보여 준다 (센서는 안 열림)
    //  - 3초마다 스스로 희미하게 깜빡여서 어둠 속에서도 위치를 알 수 있다
    public Vector2 previewIncoming = Vector2.up; // 이 반사판에 소리가 들어오는 방향 (빌더가 지정)
    public float beaconInterval = 3f;
    public SoundSensor[] linkedSensors = new SoundSensor[0]; // 이 반사판이 맞히는 센서 (빌더가 지정)
    public SoundReflector feeder; // 이 반사판으로 소리를 넘겨주는 앞 반사판 (반사판 두 개를 차례로 거쳐야 하는 퍼즐)

    // 연결된 센서가 모두 작동했으면 할 일을 마쳤다: 더 이상 빛줄기·미리보기·깜빡임을 내지 않는다 (선이 계속 떠서 정신없다는 피드백)
    public bool IsDone
    {
        get
        {
            if (linkedSensors == null || linkedSensors.Length == 0) return false;
            foreach (SoundSensor sensor in linkedSensors)
            {
                if (sensor != null && !sensor.IsActivated) return false;
            }
            return true;
        }
    }
    private PlayerController player;

    public string PromptText { get { return "E  반사판 돌리기"; } }

    private float shownAngle;       // 화면에 보이는 각도 (목표 각도까지 부드럽게 따라간다)
    private bool previewPending;
    private float nextBeaconTime;
    private EchoSystem echo;
    private EchoRevealable revealable;
    private Tint tint;

    private void Start()
    {
        shownAngle = angle;
        ApplyRotation();
        echo = FindAnyObjectByType<EchoSystem>();
        revealable = GetComponent<EchoRevealable>();
        tint = GetComponent<Tint>();
        player = FindAnyObjectByType<PlayerController>();
        nextBeaconTime = Time.time + Random.Range(0.5f, beaconInterval);
    }

    public void Interact(PlayerController player)
    {
        angle = Mathf.Repeat(angle + step, 180f); // 판은 앞뒤가 같으므로 180도마다 같은 모양
        if (turnClip != null) AudioSource.PlayClipAtPoint(turnClip, transform.position);
        previewPending = true; // 다 돌아가면 미리보기 빛줄기
    }

    private void Update()
    {
        if (Mathf.Abs(Mathf.DeltaAngle(shownAngle, angle)) > 0.01f)
        {
            shownAngle = Mathf.MoveTowardsAngle(shownAngle, angle, turnSpeed * Time.deltaTime);
            ApplyRotation();
        }
        if (IsDone)
        {
            previewPending = false;
            return;
        }
        if (previewPending && Mathf.Abs(Mathf.DeltaAngle(shownAngle, angle)) <= 0.01f)
        {
            previewPending = false;
            if (echo != null)
            {
                Preview(true); // 다 돌아간 뒤 미리보기
            }
        }

        // (가까이 가면 저절로 뜨던 미리보기 줄기는 뺐다: E 로 돌린 직후에만 보인다. 계속 떠 있어서 어지럽다는 피드백)

        if (Time.time >= nextBeaconTime)
        {
            nextBeaconTime = Time.time + beaconInterval;
            if (revealable != null)
            {
                revealable.Reveal(transform.position, tint != null ? tint.Color : Color.white, 1f, 1.2f, 0.35f);
            }
        }
    }

    // 바닥 평면(XY) 위에서 돌린다 = Z 축 회전 (2D 콜라이더도 함께 돈다)
    // 미리보기 줄기: 주파수 스테이지에서는 지금 주파수 색, 아니면 주황. 센서에 닿으면 초록 + 안내
    private void Preview(bool afterTurn)
    {
        SoundFrequency frequency = PreviewFrequency;
        Color color = new Color(1f, 0.85f, 0.4f);
        if (echo.allowFrequency)
        {
            color = frequency == SoundFrequency.Low ? echo.lowColor : frequency == SoundFrequency.High ? echo.highColor : echo.midColor;
        }
        Collider2D last = SoundBeam.Fire(this, previewIncoming, echo.beamMaterial, color, false, frequency);
        int ownReflections = SoundBeam.LastReflections;
        SoundSensor sensor = last != null ? last.GetComponent<SoundSensor>() : null;
        bool connected = sensor != null && !sensor.IsActivated && ownReflections >= sensor.requiredReflections;

        // 앞 반사판이 있는 퍼즐: 이 반사판만 센서 쪽을 봐서는 안 된다. 맨 앞 반사판부터 길이 다 이어졌는지 본다
        if (!connected && sensor != null && !sensor.IsActivated && feeder != null)
        {
            SoundReflector head = this;
            for (int guard = 0; head.feeder != null && guard < 6; guard++) head = head.feeder;
            Collider2D chainLast = SoundBeam.Fire(head, head.previewIncoming, echo.beamMaterial, color, false, frequency, false);
            connected = chainLast == last && SoundBeam.LastReflections >= sensor.requiredReflections;
            if (!connected && afterTurn)
            {
                WorldTag.Show(transform, "반사판", "출력 방향 일치. 들어오는 소리 없음", new Color(1f, 0.85f, 0.4f));
            }
        }
        if (connected && afterTurn)
        {
            // 어느 반사판이 어느 센서로 이어지는지 양쪽 위에 함께 보여 준다
            WorldTag.Show(transform, "반사판", "경로 연결됨", new Color(0.45f, 1f, 0.55f));
            WorldTag.Show(sensor.transform, "센서", "신호 대기 중", new Color(0.45f, 1f, 0.55f));
        }
        if (connected)
        {
            ObjectiveList.Complete("aim");
        }
    }

    // 주파수 스테이지에서는 지금 고른 주파수로 미리보기 (저음이면 칸막이를 지나는 길이 보인다)
    private SoundFrequency PreviewFrequency
    {
        get { return echo != null && echo.allowFrequency ? echo.frequency : SoundFrequency.Mid; }
    }

    private void ApplyRotation()
    {
        transform.rotation = Quaternion.Euler(0f, 0f, shownAngle);
    }
}
