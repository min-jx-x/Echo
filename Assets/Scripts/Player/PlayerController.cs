using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어 이동과 상호작용을 담당
// 두 세계에 한 명씩 존재하며, isControlled가 true인 쪽만 입력을 받는다
public class PlayerController : MonoBehaviour
{
    public int worldIndex;             // 0 = 내 세계, 1 = 평행세계
    public float speed = 2.4f;         // 이동 속력 (사람이 걷는 느낌)
    public float acceleration = 12f;   // 출발·멈춤이 부드러워지는 정도 (클수록 즉각적)
    public float interactRange = 1.6f; // 상호작용 가능한 거리
    public FirstPersonCamera view;     // 1인칭 시점 (바라보는 방향 기준으로 이동·상호작용)
    public bool isControlled;          // 현재 조작 중인 플레이어인지
    public bool mirrorX;               // 거울 이동: 좌우 입력을 반대로 받는다 (PlayerSwitcher 가 정한다)
    public PlayerController counterpart; // 반대편 세계의 나 (추락 충격을 전달할 대상)
    public EchoSystem echo;              // 이 세계의 에코 시스템 (없으면 Space 로 소리를 낼 수 없다)
    public EchoSystem resonanceEcho;     // 내 세계 전용: Space 를 누르면 평행세계의 같은 위치에 공명을 보낸다
    public Vector3 resonanceOffset;      // 내 세계 → 평행세계 좌표 차이
    public float footstepInterval = 1.0f; // 이만큼 걸을 때마다 발소리 에코가 난다 (한 걸음)

    public float knockbackSpeed = 6f;     // 충격으로 밀려나는 속력
    public float knockbackTime = 0.3f;    // 밀려나는 시간 (속력 x 시간 = 밀려나는 거리)

    public bool IsFalling { get; private set; }

    private Rigidbody2D playerRigidbody;
    private Tint playerTint;
    private Vector2 spawnPosition;     // 시작 위치 (떨어지면 여기로 돌아온다)
    private Vector2 knockbackVelocity;
    private float knockbackTimer;
    private float footstepDistance;    // 마지막 발소리 이후 걸은 거리

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody2D>();
        playerTint = GetComponent<Tint>();

        // 가만히 서 있어도 물리 검사(구덩이 트리거)가 계속 일어나도록 잠들지 않게 한다
        playerRigidbody.sleepMode = RigidbodySleepMode2D.NeverSleep;
        spawnPosition = transform.position;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        // 떨어지는 중에는 아무것도 못 한다
        if (IsFalling)
        {
            playerRigidbody.linearVelocity = Vector2.zero;
            return;
        }

        // 충격으로 밀려나는 중에는 조작 여부와 상관없이 밀려난다
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.deltaTime;
            playerRigidbody.linearVelocity = knockbackVelocity;
            return;
        }

        // 조작 중이 아니거나, 이미 클리어했다면 멈춰 있는다
        bool cleared = GameManager.instance != null && (GameManager.instance.isCleared || GameManager.instance.isGameOver);
        if (!isControlled || cleared || keyboard == null)
        {
            playerRigidbody.linearVelocity = Vector2.zero;
            return;
        }

        // WASD / 방향키 입력 (x = 좌우, y = 앞뒤)
        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;

        // 1인칭: 바라보는 방향(forward)을 기준으로 앞뒤, 그 오른쪽(right)을 기준으로 좌우
        Vector2 direction = input;
        if (view != null)
        {
            Vector2 forward = view.Forward2D;
            Vector2 right = new Vector2(forward.y, -forward.x);
            direction = forward * input.y + right * input.x;
        }

        // 거울 이동 중인 평행세계의 나는 좌우가 반대로 움직인다
        if (mirrorX)
        {
            direction.x = -direction.x;
        }

        // 대각선 이동이 더 빨라지지 않도록 정규화(크기 1)한 뒤 속력을 곱한다
        // 원하는 속도로 바로 바뀌지 않고 서서히 가속·감속한다 (사람이 걷기 시작하고 멈추는 느낌)
        Vector2 targetVelocity = direction.normalized * speed;
        playerRigidbody.linearVelocity = Vector2.MoveTowards(playerRigidbody.linearVelocity, targetVelocity, acceleration * Time.deltaTime);

        // 발소리: 에코가 있는 세계에서 걸으면 일정 거리마다 작은 소리가 나서 바로 주변이 보인다
        if (echo != null && direction != Vector2.zero)
        {
            footstepDistance += speed * Time.deltaTime;
            if (footstepDistance >= footstepInterval)
            {
                footstepDistance = 0f;
                echo.EmitFootstep(transform.position);
            }
        }

        // E 키: 가까이 있는 물체와 상호작용
        if (keyboard.eKey.wasPressedThisFrame)
        {
            IInteractable interactable = FindNearest<IInteractable>();
            if (interactable != null)
            {
                interactable.Interact(this);
            }
        }

        // Space 키
        //  - 평행세계: 소리를 내서 에코로 주변을 파악한다
        //  - 내 세계: 평행세계의 같은 자리에 공명을 보낸다 (Tab 으로 넘어가면 그 주변이 보인다)
        bool clap = keyboard.spaceKey.wasPressedThisFrame
            || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked);
        if (clap)
        {
            if (echo != null)
            {
                echo.TryEmitFromPlayer(transform.position);
            }
            else if (resonanceEcho != null && resonanceEcho.TryEmitResonance(transform.position + resonanceOffset))
            {
                if (GameManager.instance != null)
                {
                    GameManager.instance.ShowNotice("평행세계에 울림이 전해졌다");
                }
            }
        }

        // 마우스 오른쪽: 퍼지고 있는 손뼉 소리를 굳혀 발판으로 만든다 (음파 동결)
        // 주파수 바꾸기 (스테이지 4부터): 마우스 휠 위 = 높게, 아래 = 낮게 / 1·2·3 키로 바로 고르기
        if (echo != null && echo.allowFrequency)
        {
            float scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (scroll > 0.01f) echo.ShiftFrequency(1);
            else if (scroll < -0.01f) echo.ShiftFrequency(-1);
            if (keyboard.digit1Key.wasPressedThisFrame) echo.SetFrequency(SoundFrequency.Low);
            if (keyboard.digit2Key.wasPressedThisFrame) echo.SetFrequency(SoundFrequency.Mid);
            if (keyboard.digit3Key.wasPressedThisFrame) echo.SetFrequency(SoundFrequency.High);
        }

        if (echo != null && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
        {
            echo.TryFreeze();
        }

        // Q 키: 가까이 있는 숫자 다이얼을 한 칸 내린다
        if (keyboard.qKey.wasPressedThisFrame)
        {
            DigitDial dial = FindNearest<DigitDial>();
            if (dial != null)
            {
                dial.Decrease();
            }
        }
    }

    // 구덩이(Pit)가 호출: 떨어져서 시작점으로 돌아가고, 반대편의 나에게 충격을 전달한다
    public void Fall()
    {
        if (IsFalling)
        {
            return;
        }

        if (counterpart != null)
        {
            counterpart.KnockBack();
        }

        if (GameManager.instance != null)
        {
            GameManager.instance.ShowNotice(counterpart != null ? "추락! 충격이 반대편 세계로 전해졌다" : "추락!");
        }

        if (echo != null)
        {
            echo.RefillFreeze();
        }

        StartCoroutine(FallRoutine());
    }

    // 추락 연출: 작아지며 사라졌다가 시작점에서 다시 나타난다
    private IEnumerator FallRoutine()
    {
        IsFalling = true;
        Vector3 originalScale = transform.localScale;

        float time = 0f;
        while (time < 0.4f)
        {
            time += Time.deltaTime;
            transform.localScale = originalScale * Mathf.Lerp(1f, 0.1f, time / 0.4f);
            yield return null;
        }

        playerRigidbody.position = spawnPosition;
        transform.position = spawnPosition;
        transform.localScale = originalScale;
        IsFalling = false;
    }

    // 반대편 세계의 내가 떨어졌을 때: 시작점 쪽으로 잠깐 밀려나고 빨갛게 깜빡인다
    // (발판 위에 서 있었다면 밀려 내려와서, 발판이 만들던 다리가 사라질 수 있다)
    public void KnockBack()
    {
        if (IsFalling)
        {
            return;
        }

        Vector2 toSpawn = spawnPosition - playerRigidbody.position;
        knockbackVelocity = toSpawn.magnitude > 0.1f ? toSpawn.normalized * knockbackSpeed : Vector2.zero;
        knockbackTimer = knockbackTime;
        StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        Color original = playerTint.Color;
        for (int i = 0; i < 3; i++)
        {
            playerTint.Color = new Color(1f, 0.3f, 0.3f, original.a);
            yield return new WaitForSeconds(0.08f);
            playerTint.Color = original;
            yield return new WaitForSeconds(0.08f);
        }
    }

    // 상호작용 범위 안에서 T 컴포넌트를 가진 가장 가까운 물체를 찾는다 (없으면 null)
    // T 에는 인터페이스(IInteractable)나 클래스(DigitDial) 모두 올 수 있다
    private T FindNearest<T>() where T : class
    {
        Collider2D[] colliders = Physics2D.OverlapCircleAll(transform.position, interactRange);

        T nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider2D collider in colliders)
        {
            T target = collider.GetComponent<T>();
            if (target == null)
            {
                continue;
            }

            // 1인칭: 바라보는 방향 앞쪽(약 ±60도 안)에 있는 것만 고른다
            Vector2 toTarget = (Vector2)(collider.transform.position - transform.position);
            if (view != null && toTarget.sqrMagnitude > 0.01f && Vector2.Dot(toTarget.normalized, view.Forward2D) < 0.5f)
            {
                continue;
            }

            float distance = Vector2.Distance(transform.position, collider.transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = target;
            }
        }

        return nearest;
    }
}
