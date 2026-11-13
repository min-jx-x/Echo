using UnityEngine;
using UnityEngine.UI;

// 귀신: 내 세계에 있지만 내 눈에는 보이지 않는다
// 벽을 통과해 천천히 나를 쫓아오고, 닿으면 스테이지를 처음부터 다시 해야 한다
// 평행세계의 나가 낸 음파가 귀신의 "울림"(GhostEcho)에 닿으면
//   - 내 화면에 잠깐 모습이 드러나고
//   - 소리가 가까운 곳에서 났다면 나에게서 먼 쪽으로 밀려나며 잠시 멈춘다 (멈춘 동안에는 닿아도 안전)
//     한 번 밀려난 뒤에는 잠깐 동안 다시 밀려나지 않는다 (에코를 연타해도 계속 묶어 둘 수는 없다)
// 가까이 올수록 내 화면 가장자리가 어두워진다 (방향은 알려주지 않는 단서)
public class Ghost : MonoBehaviour
{
    public PlayerController target;     // 쫓는 대상 (내 세계의 나)
    public Transform echoProxy;         // 평행세계 쪽 울림. 귀신과 같은 상대 위치를 따라다닌다
    public Vector3 proxyOffset;         // 두 세계 사이의 거리 (평행세계 원점 - 내 세계 원점)
    public Image dangerVignette;        // 내 화면 가장자리를 어둡게 하는 이미지
    public GlitchOverlay glitch;        // 가까울수록 화면 글리치가 잦아진다

    public float speed = 0.9f;          // 이동 속력 (플레이어는 5)
    public float startDelay = 2f;       // 시작 후 움직이기 전까지 기다리는 시간
    public float revealTime = 1.2f;     // 음파에 맞았을 때 모습이 보이는 시간
    public float stunTime = 1f;         // 음파에 맞았을 때 멈추는 시간
    public float pushDistance = 2f;     // 음파에 맞았을 때 밀려나는 거리
    public float pushRange = 4f;        // 소리가 난 곳이 이 거리 안일 때만 밀려난다 (멀면 모습만 드러남)
    public float scareCooldown = 3f;    // 한 번 밀려난 뒤 다시 밀려날 수 있을 때까지의 시간
    public float dangerRange = 4f;      // 이 거리 안으로 들어오면 화면 가장자리가 어두워지기 시작
    public Vector2 roomHalfSize = new Vector2(4.2f, 5.2f); // 방 밖으로 밀려나지 않게 하는 범위

    private Renderer[] ghostRenderers;
    private Rigidbody2D ghostRigidbody;
    private Vector2 roomCenter;
    private float elapsed;
    private float revealTimer;
    private float stunTimer;
    private float pushTimer;
    private float scareTimer;
    private Vector2 pushVelocity;

    private const float PushDuration = 0.25f;

    private void Awake()
    {
        ghostRenderers = GetComponentsInChildren<Renderer>(true);
        ghostRigidbody = GetComponent<Rigidbody2D>();
        roomCenter = transform.parent != null ? (Vector2)transform.parent.position : Vector2.zero;
        SetAlpha(0f);
    }

    private void Update()
    {
        // 평행세계의 울림을 같은 상대 위치로 옮긴다
        if (echoProxy != null)
        {
            echoProxy.position = transform.position + proxyOffset;
        }

        // 음파에 맞은 직후에만 보이고 서서히 사라진다
        revealTimer -= Time.deltaTime;
        SetAlpha(revealTimer > 0f ? Mathf.Clamp01(revealTimer / revealTime) * 0.9f : 0f);

        // 가까울수록 화면 가장자리가 어두워진다
        if (dangerVignette != null && target != null)
        {
            float distance = Vector2.Distance(transform.position, target.transform.position);
            float danger = Mathf.Clamp01(1f - distance / dangerRange);
            Color color = dangerVignette.color;
            color.a = danger * 0.9f;
            dangerVignette.color = color;

            if (glitch != null)
            {
                glitch.dangerLevel = danger;
            }
        }
    }

    // 물리 이동은 FixedUpdate 에서 (Rigidbody2D.MovePosition)
    private void FixedUpdate()
    {
        elapsed += Time.fixedDeltaTime;
        scareTimer -= Time.fixedDeltaTime;
        if (target == null || elapsed < startDelay || IsGameStopped())
        {
            return;
        }

        Vector2 position = ghostRigidbody.position;

        if (pushTimer > 0f)
        {
            pushTimer -= Time.fixedDeltaTime;
            ghostRigidbody.MovePosition(ClampToRoom(position + pushVelocity * Time.fixedDeltaTime));
            return;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;
            return;
        }

        // 벽을 무시하고 나를 향해 곧장 다가온다
        Vector2 toTarget = (Vector2)target.transform.position - position;
        if (toTarget.sqrMagnitude > 0.0001f)
        {
            ghostRigidbody.MovePosition(position + toTarget.normalized * speed * Time.fixedDeltaTime);
        }
    }

    // EchoSystem 이 호출: 음파가 평행세계 쪽 울림에 닿았다
    // echoOrigin = 소리가 난 위치 / strong = 일부러 낸 큰 소리(Space)인지 (발소리는 false)
    public void OnEchoHit(Vector2 echoOrigin, bool strong)
    {
        // 소리가 어디서 났든 모습은 드러난다
        revealTimer = revealTime;

        // 발소리였거나, 밀려난 지 얼마 안 됐거나, 소리가 너무 멀리서 났으면 밀려나지 않는다
        if (!strong || scareTimer > 0f || target == null || echoProxy == null)
        {
            return;
        }
        if (Vector2.Distance(echoOrigin, echoProxy.position) > pushRange)
        {
            return;
        }

        scareTimer = scareCooldown;

        stunTimer = stunTime;
        Vector2 away = ghostRigidbody.position - (Vector2)target.transform.position;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = Vector2.up;
        }
        pushVelocity = away.normalized * (pushDistance / PushDuration);
        pushTimer = PushDuration;
    }

    // 나와 겹쳐 있으면 잡힌다. 단, 음파에 맞아 멈춰 있는 동안은 안전하다
    private void OnTriggerStay2D(Collider2D other)
    {
        if (stunTimer > 0f || pushTimer > 0f || IsGameStopped())
        {
            return;
        }

        if (other.GetComponent<PlayerController>() == target)
        {
            GameManager.instance.GameOver("과거의 나에게 붙잡혔다.  프로세스가 종료되었습니다.");
        }
    }

    private bool IsGameStopped()
    {
        return GameManager.instance != null && (GameManager.instance.isCleared || GameManager.instance.isGameOver);
    }

    private Vector2 ClampToRoom(Vector2 point)
    {
        point.x = Mathf.Clamp(point.x, roomCenter.x - roomHalfSize.x, roomCenter.x + roomHalfSize.x);
        point.y = Mathf.Clamp(point.y, roomCenter.y - roomHalfSize.y, roomCenter.y + roomHalfSize.y);
        return point;
    }

    // 3D 모델은 반투명 대신 "보임/숨김"으로 표현한다
    // 사라지기 직전에는 깜빡여서 곧 안 보이게 된다는 걸 알려 준다
    private void SetAlpha(float alpha)
    {
        bool visible = alpha > 0.3f || (alpha > 0f && Mathf.Repeat(Time.time * 12f, 1f) > 0.5f);
        foreach (Renderer ghostRenderer in ghostRenderers)
        {
            ghostRenderer.enabled = visible;
        }
    }
}
