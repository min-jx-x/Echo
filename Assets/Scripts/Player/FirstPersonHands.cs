using System.Collections;
using UnityEngine;

// 1인칭 손 (AI 3D 모델 hand.obj, 오른손 하나를 좌우로 뒤집어 왼손으로 쓴다)
//  평소에는 화면 아래로 내려가 있어 보이지 않는다. 소리를 낼 때만 올라오고, 그 순간 윤곽이 빛난다
//  (세계관: 소리가 닿은 곳만 보인다 → 내 손도 손뼉을 치는 순간에만 보인다)
//   - 2 손뼉: 두 손이 올라와 마주친다
//   - 3 손가락 튕기기: 오른손만 올라와 손목을 튕긴다
//   - 1 발 구르기: 손 대신 화면이 아래로 "쿵" 내려갔다 올라온다
//  걷는 중이면 손이 걸음에 맞춰 살짝 흔들린다
public class FirstPersonHands : MonoBehaviour
{
    public static FirstPersonHands instance;

    public Transform leftHand;    // 손목이 원점에 오도록 빌더가 만든 손 (카메라의 자식)
    public Transform rightHand;
    public PlayerController player;

    // 카메라 기준 위치 (x 오른쪽, y 위, z 앞)
    public Vector3 restRight = new Vector3(0.16f, -0.42f, 0.32f);   // 화면 아래 (안 보이는 곳)
    public Vector3 readyRight = new Vector3(0.11f, -0.17f, 0.32f);  // 손뼉 직전 (벌린 손)
    public Vector3 contactRight = new Vector3(0.025f, -0.15f, 0.33f); // 마주친 순간
    public float palmTurn = -90f;   // 모델 손바닥(+Z)을 왼쪽(화면 가운데)으로 돌리는 각도 (모델 방향이 다르면 이 값만 바꾼다)
    public float fingerTilt = 20f;  // 손가락을 앞으로 기울이는 각도
    private Quaternion rightRotation;
    public float bobAmount = 0.008f;

    private EchoRevealable leftOutline;
    private EchoRevealable rightOutline;
    private Vector3 leftPos, rightPos;
    private Quaternion rightExtra = Quaternion.identity;
    private Coroutine routine;
    private float bobPhase;

    private void Awake()
    {
        instance = this;
        // 먼저 세로축으로 돌려 손바닥이 가운데를 보게 → 그다음 카메라 x 축으로 손가락을 앞으로 기울인다
        rightRotation = Quaternion.Euler(fingerTilt, 0f, 0f) * Quaternion.Euler(0f, palmTurn, 0f);
    }

    private void Start()
    {
        leftOutline = leftHand != null ? leftHand.GetComponent<EchoRevealable>() : null;
        rightOutline = rightHand != null ? rightHand.GetComponent<EchoRevealable>() : null;
        // 손이 잘 안 보인다는 피드백: 손 윤곽만 더 진하고 조금 더 오래 남게 (주변 벽보다 밝게)
        foreach (EchoRevealable outline in new[] { leftOutline, rightOutline })
        {
            if (outline == null) continue;
            outline.intensity = 1.8f;
            outline.pulseTime = 0.55f;
            outline.afterglow = 0.45f;
        }
        leftPos = Mirror(restRight);
        rightPos = restRight;
        Apply();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // EchoSystem 이 소리를 낼 때 부른다
    public void Play(SoundFrequency frequency, Color color)
    {
        if (routine != null) StopCoroutine(routine);
        switch (frequency)
        {
            case SoundFrequency.Low: routine = StartCoroutine(Stomp()); break;
            case SoundFrequency.High: routine = StartCoroutine(Snap(color)); break;
            default: routine = StartCoroutine(Clap(color)); break;
        }
    }

    private IEnumerator Clap(Color color)
    {
        // 올라오며 벌리기 (0.07초) → 마주치기 (0.05초) → 잠깐 → 내려가기 (0.25초)
        yield return Move(readyRight, true, 0.07f);
        yield return Move(contactRight, true, 0.05f);
        Glow(leftOutline, color);
        Glow(rightOutline, color);
        yield return new WaitForSeconds(0.06f);
        yield return Move(restRight, true, 0.25f);
        routine = null;
    }

    private IEnumerator Snap(Color color)
    {
        // 오른손만: 올라오기 → 손목을 빠르게 튕기기 → 내려가기 (왼손은 그대로 아래)
        Vector3 up = new Vector3(0.09f, -0.16f, 0.3f);
        yield return Move(up, false, 0.08f);
        rightExtra = Quaternion.Euler(0f, 0f, -25f);
        Apply();
        Glow(rightOutline, color);
        yield return new WaitForSeconds(0.05f);
        for (float t = 0f; t < 0.12f; t += Time.deltaTime)
        {
            rightExtra = Quaternion.Slerp(Quaternion.Euler(0f, 0f, -25f), Quaternion.identity, t / 0.12f);
            Apply();
            yield return null;
        }
        rightExtra = Quaternion.identity;
        yield return Move(restRight, false, 0.25f);
        routine = null;
    }

    private IEnumerator Stomp()
    {
        // 화면이 아래로 쿵: 0.06초 만에 8cm 내려갔다가 0.3초에 걸쳐 돌아온다 + 짧은 흔들림
        FirstPersonCamera cam = FirstPersonCamera.instance;
        FirstPersonCamera.Shake(0.6f, 0.2f);
        if (cam == null) yield break;
        for (float t = 0f; t < 0.06f; t += Time.deltaTime)
        {
            cam.extraHeight = -0.08f * (t / 0.06f);
            yield return null;
        }
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            cam.extraHeight = -0.08f * (1f - Mathf.SmoothStep(0f, 1f, t / 0.3f));
            yield return null;
        }
        cam.extraHeight = 0f;
        routine = null;
    }

    // E 상호작용 (반사판 돌리기, 버튼 누르기): 오른손을 앞으로 뻗었다가 돌아온다
    public void Press()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(PressRoutine());
    }

    private IEnumerator PressRoutine()
    {
        Vector3 reach = new Vector3(0.08f, -0.14f, 0.42f);
        yield return Move(reach, false, 0.1f);
        rightExtra = Quaternion.Euler(-25f, 0f, 0f); // 손끝을 앞으로 눕혀 미는 모양
        Apply();
        Glow(rightOutline, new Color(0.85f, 0.95f, 1f));
        yield return new WaitForSeconds(0.1f);
        rightExtra = Quaternion.identity;
        yield return Move(restRight, false, 0.25f);
        routine = null;
    }

    // 반사판 돌리기: 오른손을 뻗어 판을 잡고 손목을 돌렸다가 돌아온다
    public void Turn()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(TurnRoutine());
    }

    private IEnumerator TurnRoutine()
    {
        Vector3 reach = new Vector3(0.07f, -0.15f, 0.4f);
        yield return Move(reach, false, 0.1f);
        Glow(rightOutline, new Color(0.85f, 0.95f, 1f));
        // 손목 돌리기: 앞을 보는 축(z)으로 0 → -50도 (반사판이 45도씩 도는 느낌)
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            rightExtra = Quaternion.AngleAxis(-50f * Mathf.SmoothStep(0f, 1f, t / 0.2f), Quaternion.Inverse(rightRotation) * Vector3.forward);
            Apply();
            yield return null;
        }
        yield return new WaitForSeconds(0.05f);
        rightExtra = Quaternion.identity;
        yield return Move(restRight, false, 0.25f);
        routine = null;
    }

    // 오른손을 target 으로 (both 면 왼손도 좌우 대칭으로) seconds 동안 옮긴다
    private IEnumerator Move(Vector3 target, bool both, float seconds)
    {
        Vector3 fromR = rightPos, fromL = leftPos;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            rightPos = Vector3.Lerp(fromR, target, k);
            if (both) leftPos = Vector3.Lerp(fromL, Mirror(target), k);
            Apply();
            yield return null;
        }
        rightPos = target;
        if (both) leftPos = Mirror(target);
        Apply();
    }

    private void Update()
    {
        // 걸을 때 걸음에 맞춰 살짝 흔들림 (손이 올라와 있을 때만 보인다)
        float speed = player != null ? player.GetComponent<Rigidbody2D>().linearVelocity.magnitude : 0f;
        if (speed > 0.1f) bobPhase += Time.deltaTime * 9f;
        Apply();
    }

    private void Apply()
    {
        Vector3 bob = new Vector3(0f, Mathf.Sin(bobPhase) * bobAmount, 0f);
        Vector3 bobL = new Vector3(0f, Mathf.Sin(bobPhase + Mathf.PI) * bobAmount, 0f);
        if (rightHand != null)
        {
            rightHand.localPosition = rightPos + bob;
            rightHand.localRotation = rightRotation * rightExtra;
        }
        if (leftHand != null)
        {
            leftHand.localPosition = leftPos + bobL;
            leftHand.localRotation = MirrorRotation(rightRotation); // 왼손: 크기 x 를 -1 로 뒤집고, 회전도 좌우 대칭으로
        }
    }

    // 좌우(x) 거울 대칭 회전: 쿼터니언 (x, y, z, w) → (x, -y, -z, w)
    private static Quaternion MirrorRotation(Quaternion q)
    {
        return new Quaternion(q.x, -q.y, -q.z, q.w);
    }

    private static Vector3 Mirror(Vector3 v)
    {
        return new Vector3(-v.x, v.y, v.z);
    }

    private void Glow(EchoRevealable outline, Color color)
    {
        if (outline == null) return;
        outline.Reveal(outline.transform.position, color, 2f, 0.9f, 1f);
    }
}
