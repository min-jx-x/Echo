using UnityEngine;
using UnityEngine.InputSystem;

// 1인칭 시점 카메라 (플레이어의 눈 위치에 붙어 있다)
// 이 게임의 바닥은 XY 평면이고 카메라 쪽(-Z)이 "위"다.
//  - yaw(좌우 회전): 바닥 평면 위에서 바라보는 방향. 0도 = +X(오른쪽), 90도 = +Y(북쪽, 출구 방향)
//  - pitch(위아래 회전): 위(-Z)를 볼수록 +, 아래를 볼수록 -
// 마우스를 좌우로 움직이면 yaw, 위아래로 움직이면 pitch 가 바뀌고,
// 두 각도로 바라보는 방향 벡터를 만들어 Quaternion.LookRotation 으로 카메라를 돌린다
public class FirstPersonCamera : MonoBehaviour
{
    public PlayerController player;     // 이 카메라의 주인 (조작 중일 때만 마우스를 받는다)
    public float sensitivity = 0.12f;   // 마우스 감도 (멀미가 나면 낮춘다)
    public float yaw = 90f;             // 처음에는 북쪽(출구 쪽)을 본다
    public float pitch = 0f;
    public float maxPitch = 70f;        // 위아래로 볼 수 있는 최대 각도
    public float bobAmount = 0.025f;    // 걸을 때 고개가 위아래로 흔들리는 정도
    public float bobPerUnit = 3.2f;     // 1만큼 걸을 때 흔들림이 진행되는 정도 (걸음 박자)

    public static FirstPersonCamera instance; // 어디서든 Shake 를 부를 수 있게
    public static bool Cinematic;             // 연출이 시점을 잡고 있는 동안 마우스로 돌리지 못한다 (작성자 서명 뒤 돌아보기)
    [HideInInspector] public float extraRoll;   // 연출용 기울기 (도)
    [HideInInspector] public float extraHeight; // 연출용 추가 높이 (스테이지 0 시작: 위에서 떨어진다)

    private Vector3 basePosition;       // 원래 눈 위치
    private float shakeAmount;          // 화면 흔들림 세기 (도)
    private float shakeTime;            // 남은 흔들림 시간
    private float shakeDuration;
    private float bobPhase;
    private Rigidbody2D playerBody;

    // 바닥 평면 위에서 바라보는 방향 (이동 방향 계산에 쓴다)
    public Vector2 Forward2D
    {
        get { return new Vector2(Mathf.Cos(yaw * Mathf.Deg2Rad), Mathf.Sin(yaw * Mathf.Deg2Rad)); }
    }

    private void Awake()
    {
        instance = this;
        Cinematic = false;
    }

    // 화면 흔들림 (퍼즐 정답, 유리 파괴 같은 "손맛" 연출). amount = 최대 각도, duration = 초
    public static void Shake(float amount, float duration)
    {
        if (instance == null)
        {
            return;
        }
        if (amount >= instance.shakeAmount * (instance.shakeTime / Mathf.Max(instance.shakeDuration, 0.01f)))
        {
            instance.shakeAmount = amount;
            instance.shakeTime = duration;
            instance.shakeDuration = duration;
        }
    }

    private void Start()
    {
        basePosition = transform.localPosition;
        if (player != null)
        {
            playerBody = player.GetComponent<Rigidbody2D>();
        }
        ApplyRotation();
    }

    // 플레이어 이동(Update)이 끝난 뒤에 시점을 맞춘다
    private void LateUpdate()
    {
        bool stopped = GameManager.instance != null && (GameManager.instance.isCleared || GameManager.instance.isGameOver);
        bool canLook = player != null && player.isControlled && !stopped && !PauseMenu.IsPaused && !Cinematic
            && Cursor.lockState == CursorLockMode.Locked && Mouse.current != null;

        if (canLook)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw -= delta.x * sensitivity * PauseMenu.SensitivityScale;   // 마우스 오른쪽 = 오른쪽으로 돈다 (위에서 볼 때 시계 방향 = 각도 감소)
            pitch += delta.y * sensitivity * PauseMenu.SensitivityScale; // 마우스 위 = 위를 본다
            pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);
        }

        ApplyRotation();
        ApplyHeadBob();
    }

    // 걷는 속도에 맞춰 눈높이가 살짝 오르내린다 (걸음마다 한 번씩)
    private void ApplyHeadBob()
    {
        float moving = playerBody != null && playerBody.simulated ? playerBody.linearVelocity.magnitude : 0f;
        bobPhase += moving * bobPerUnit * Time.deltaTime;
        float strength = Mathf.Clamp01(moving / 2f);
        float offset = Mathf.Sin(bobPhase) * bobAmount * strength;
        float jump = player != null ? player.JumpOffset : 0f; // 점프하면 눈높이가 올라간다
        transform.localPosition = basePosition + new Vector3(0f, 0f, -offset - jump - extraHeight); // -Z 가 위
    }

    // 자동으로 걸어갈 때(방 전환) 걷는 방향으로 고개를 천천히 돌린다
    public void TurnTowards(Vector2 direction, float deltaTime)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }
        float targetYaw = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 240f * deltaTime);
        pitch = Mathf.MoveTowards(pitch, 0f, 90f * deltaTime);
    }

    private void ApplyRotation()
    {
        float y = yaw * Mathf.Deg2Rad;
        float p = pitch * Mathf.Deg2Rad;
        Vector3 forward = new Vector3(Mathf.Cos(y) * Mathf.Cos(p), Mathf.Sin(y) * Mathf.Cos(p), -Mathf.Sin(p));
        transform.rotation = Quaternion.LookRotation(forward, Vector3.back); // 위쪽 = -Z
        if (extraRoll != 0f) transform.rotation *= Quaternion.Euler(0f, 0f, extraRoll);

        // 흔들림: 남은 시간에 비례해 약해지는 무작위 회전
        if (shakeTime > 0f)
        {
            shakeTime -= Time.deltaTime;
            float power = shakeAmount * Mathf.Clamp01(shakeTime / Mathf.Max(shakeDuration, 0.01f));
            transform.rotation *= Quaternion.Euler(Random.Range(-power, power), Random.Range(-power, power), Random.Range(-power, power) * 0.5f);
        }
    }
}
