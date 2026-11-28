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
    public float previewDistance = 2.5f;   // 이 거리 안으로 다가가면 E 를 누르지 않아도 궤적이 보인다
    private float nextNearPreviewTime;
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

    private static bool explained; // 이 스테이지에서 설명을 이미 보여 줬는지

    private void OnDestroy()
    {
        explained = false; // 다음 스테이지에서 다시 설명
    }

    private void Update()
    {
        if (Mathf.Abs(Mathf.DeltaAngle(shownAngle, angle)) > 0.01f)
        {
            shownAngle = Mathf.MoveTowardsAngle(shownAngle, angle, turnSpeed * Time.deltaTime);
            ApplyRotation();
        }
        else if (previewPending)
        {
            previewPending = false;
            if (echo != null)
            {
                Preview(true); // 다 돌아간 뒤 미리보기
            }
        }

        // 처음 다가가면 반사판이 무엇인지 한 줄로 알려 준다 (한 스테이지에 한 번)
        if (!explained && player != null && Vector2.Distance(player.transform.position, transform.position) < previewDistance + 0.5f)
        {
            explained = true;
            if (GameManager.instance != null)
                GameManager.instance.ShowNotice("반사판 — 손뼉 소리를 꺾어 멀리 보낸다.  E로 돌려 줄기를 센서에 맞춰라", new Color(1f, 0.85f, 0.4f));
        }

        // 가까이 있으면 1.2초마다 미리보기 줄기
        if (player != null && echo != null && Time.time >= nextNearPreviewTime
            && Vector2.Distance(player.transform.position, transform.position) < previewDistance)
        {
            nextNearPreviewTime = Time.time + 1.2f;
            Preview(false);
        }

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
        SoundSensor sensor = last != null ? last.GetComponent<SoundSensor>() : null;
        bool connected = sensor != null && !sensor.IsActivated;
        if (connected && afterTurn && GameManager.instance != null)
        {
            GameManager.instance.ShowNotice("길이 이어졌다", new Color(0.45f, 1f, 0.55f));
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
