using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어 이동과 상호작용을 담당
// 두 세계에 한 명씩 존재하며, isControlled가 true인 쪽만 입력을 받는다
public class PlayerController : MonoBehaviour
{
    public int worldIndex;             // 0 = 내 세계, 1 = 평행세계
    public float speed = 5f;           // 이동 속력
    public float interactRange = 1.2f; // 상호작용 가능한 거리
    public bool isControlled;          // 현재 조작 중인 플레이어인지

    private Rigidbody2D playerRigidbody;

    private void Awake()
    {
        playerRigidbody = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        // 조작 중이 아니거나, 이미 클리어했다면 멈춰 있는다
        bool cleared = GameManager.instance != null && GameManager.instance.isCleared;
        if (!isControlled || cleared || keyboard == null)
        {
            playerRigidbody.linearVelocity = Vector2.zero;
            return;
        }

        // WASD / 방향키 입력을 방향 벡터로 변환
        Vector2 direction = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;

        // 대각선 이동이 더 빨라지지 않도록 정규화(크기 1)한 뒤 속력을 곱한다
        playerRigidbody.linearVelocity = direction.normalized * speed;

        // E 키: 가까이 있는 물체와 상호작용
        if (keyboard.eKey.wasPressedThisFrame)
        {
            IInteractable interactable = FindNearest<IInteractable>();
            if (interactable != null)
            {
                interactable.Interact(this);
            }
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
