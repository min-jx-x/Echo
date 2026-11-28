using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 방과 방 사이를 끊김 없이 이어 주는 연출
// 클리어하면: 위쪽 벽의 출구 문이 열리고 → 두 캐릭터가 직접 문 앞으로 걸어가 문을 지나 다음 방으로 들어간다
//            → 카메라도 함께 문 너머 "다음 방의 겉모습(미리보기)"으로 올라간다
//            → 캐릭터가 다음 방의 시작 위치에 도착하면 진짜 다음 스테이지 씬을 불러온다
// 다음 씬의 카메라와 캐릭터는 지금 도착한 것과 같은 위치에서 시작하므로, 한 캐릭터로 쭉 이어져 보인다
// (미리보기는 빌더가 다음 스테이지 씬에서 벽·바닥 같은 겉모습만 복사해 만든 껍데기다. 장치나 판정은 없다)
public class RoomTransition : MonoBehaviour
{
    public Camera[] cameras;            // 두 세계의 카메라
    public HeightAnimator[] exitDoors;  // 열릴 출구 문 (두 세계)
    public GameObject[] previews;       // 다음 방 미리보기 (두 세계, 처음엔 꺼져 있음)
    public Light[] roomLights;          // 지금 방의 조명 (이동하며 서서히 끈다)
    public Image fadeImage;             // 화면을 검게 덮는 판 (타이틀에서 올 때, 엔딩으로 갈 때)
    public Transform[] players;         // 두 세계의 캐릭터
    public Vector3[] arrivalPoints;     // 다음 방에서 캐릭터가 서 있어야 할 자리 (다음 씬의 시작 위치와 같다)
    public GameObject[] dimOverlays;    // 조작 중이 아닌 세계를 덮는 판
    public bool[] nextDimmed;           // 다음 방이 시작될 때 각 세계가 어둡게 덮여 있는지 (넘어가는 순간 바뀌지 않게 미리 맞춘다)
    public float walkSpeed = 2.4f; // 플레이어 걷는 속도와 같게
    public string nextScene;
    public float roomPitch = 12f;       // 방과 방 사이 거리 (다음 방은 위쪽으로 이만큼 떨어져 있다)
    public float moveDuration = 1.8f;
    public float doorOpenWait = 1.4f;   // 문이 충분히 올라갈 때까지 기다렸다가 걸어간다 (문을 뚫고 지나가 보이지 않게)

    // 앞 방에서 이어서 들어왔는지 (그렇다면 검은 화면에서 시작하지 않는다)
    private static bool arrivedFromRoom;

    private void Start()
    {
        if (fadeImage != null)
        {
            if (arrivedFromRoom)
            {
                SetFade(0f);
            }
            else
            {
                StartCoroutine(FadeIn());
            }
        }
        arrivedFromRoom = false;

        // 다음 방 미리보기는 처음부터 켜 둔다: 윤곽선 계산을 장면 시작 때 미리 끝내서, 문이 열리는 순간 끊기지 않게
        // (닫힌 출구 문 너머라 보이지 않고, 조명도 없어 어둡다)
        foreach (GameObject preview in previews)
        {
            if (preview != null) preview.SetActive(true);
        }
    }

    public void Play()
    {
        StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        yield return new WaitForSeconds(0.4f);

        // 출구 문이 열리고, 다음 방이 "로딩"된다 (짧은 글리치)
        foreach (HeightAnimator door in exitDoors)
        {
            door.SetRaised(false, false);
            StartCoroutine(DoorOpenEffect(door));
        }

        bool hasPreview = false;
        Light[] previewLights = new Light[0];
        float[] previewTargets = new float[0];
        foreach (GameObject preview in previews)
        {
            if (preview == null)
            {
                continue;
            }
            hasPreview = true;
            preview.SetActive(true);
        }
        if (hasPreview)
        {
            System.Collections.Generic.List<Light> lights = new System.Collections.Generic.List<Light>();
            foreach (GameObject preview in previews)
            {
                if (preview != null)
                {
                    lights.AddRange(preview.GetComponentsInChildren<Light>());
                }
            }
            previewLights = lights.ToArray();
            previewTargets = new float[previewLights.Length];
            for (int i = 0; i < previewLights.Length; i++)
            {
                previewTargets[i] = previewLights[i].intensity;
                previewLights[i].intensity = 0f; // 다음 방 조명은 꺼진 상태에서 서서히 켜진다
            }
        }

        if (GlitchOverlay.instance != null)
        {
            GlitchOverlay.instance.Burst(0.25f, 0.6f);
        }

        // 화면 덮개를 다음 방이 시작될 때의 상태로 맞춘다
        for (int i = 0; i < dimOverlays.Length && i < nextDimmed.Length; i++)
        {
            if (dimOverlays[i] != null)
            {
                dimOverlays[i].SetActive(nextDimmed[i]);
            }
        }

        yield return new WaitForSeconds(doorOpenWait);

        // 캐릭터가 직접 걸어간다: 물리는 잠시 끄고 정해진 길을 따라 옮긴다
        // 1) 출구 문 바로 앞 → 2) 문을 지나 다음 방의 시작 위치
        Vector3[] doorPoints = new Vector3[players.Length];
        Vector3[] targets = new Vector3[players.Length];
        for (int i = 0; i < players.Length; i++)
        {
            Rigidbody2D body = players[i].GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.simulated = false;
            }

            Transform worldRoot = players[i].parent;
            doorPoints[i] = worldRoot.position + new Vector3(0f, 4.8f, 0f);
            targets[i] = i < arrivalPoints.Length && hasPreview
                ? arrivalPoints[i]
                : worldRoot.position + new Vector3(0f, 9f, 0f); // 마지막 방: 문 너머로 걸어 나간다
            StartCoroutine(Walk(players[i], doorPoints[i], targets[i]));
        }

        // 캐릭터가 문 앞에 거의 다다르면 카메라가 따라 올라가기 시작한다
        float waitTime = 0f;
        while (waitTime < 2f && !AllNear(doorPoints, 1.2f))
        {
            waitTime += Time.deltaTime;
            yield return null;
        }

        // 카메라를 위쪽(다음 방)으로 부드럽게 옮긴다. 지금 방 조명은 꺼지고, 다음 방 조명은 켜진다
        Vector3[] startPositions = new Vector3[cameras.Length];
        for (int i = 0; i < cameras.Length; i++)
        {
            startPositions[i] = cameras[i].transform.position;
        }
        float[] lightStart = new float[roomLights.Length];
        for (int i = 0; i < roomLights.Length; i++)
        {
            lightStart[i] = roomLights[i].intensity;
        }

        float time = 0f;
        while (time < moveDuration)
        {
            time += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, time / moveDuration);

            for (int i = 0; i < cameras.Length; i++)
            {
                cameras[i].transform.position = startPositions[i] + Vector3.up * roomPitch * k;
            }
            for (int i = 0; i < roomLights.Length; i++)
            {
                roomLights[i].intensity = lightStart[i] * (1f - k);
            }
            for (int i = 0; i < previewLights.Length; i++)
            {
                previewLights[i].intensity = previewTargets[i] * k;
            }

            // 미리보기가 없으면(마지막 방 → 엔딩) 화면을 검게 덮는다
            if (!hasPreview)
            {
                SetFade(k);
            }
            yield return null;
        }

        // 캐릭터가 다음 방 자리에 도착할 때까지 기다린다
        waitTime = 0f;
        while (waitTime < 2f && !AllNear(targets, 0.05f))
        {
            waitTime += Time.deltaTime;
            yield return null;
        }

        arrivedFromRoom = hasPreview;
        SceneManager.LoadScene(nextScene);
    }

    // 문이 열리는 연출: 문 윤곽이 하얗게 빛나며 내려가고, 열린 틈으로 빛이 흘러 들어가 다음 방의 윤곽이 앞에서부터 차례로 드러난다
    // (예전에는 문이 내려가면 그 너머가 그냥 검은 화면이었다)
    private IEnumerator DoorOpenEffect(HeightAnimator door)
    {
        Vector2 doorway = door.transform.position;
        EchoRevealable doorOutline = door.GetComponent<EchoRevealable>();
        Color glow = new Color(0.85f, 0.95f, 1f);
        EchoSystem echo = FindAnyObjectByType<EchoSystem>();
        if (echo != null && echo.rippleMaterial != null)
        {
            EchoRipple.Spawn(doorway, echo.rippleMaterial, glow, 6f, 2);
        }

        // 문이 내려가는 동안 문 윤곽이 계속 빛난다
        for (float t = 0f; t < 0.6f; t += 0.08f)
        {
            if (doorOutline != null) doorOutline.Reveal(doorway, glow, 3f, 0.8f, 1f);
            yield return new WaitForSeconds(0.08f);
        }

        // 열린 틈으로 빛이 퍼져 나간다: 다음 방(미리보기)의 벽·바닥이 문에서 가까운 곳부터 드러난다
        System.Collections.Generic.List<EchoRevealable> targets = new System.Collections.Generic.List<EchoRevealable>();
        foreach (GameObject preview in previews)
        {
            if (preview != null) targets.AddRange(preview.GetComponentsInChildren<EchoRevealable>());
        }
        Vector2 inside = doorway + Vector2.up * 0.6f;
        for (float radius = 0.5f; radius <= 13f; radius += 0.6f)
        {
            foreach (EchoRevealable target in targets)
            {
                if (target != null) target.Reveal(inside, glow, radius, 3.5f, 0.75f);
            }
            if (doorOutline != null && radius < 3f) doorOutline.Reveal(doorway, glow, 3f, 0.8f, 1f);
            yield return new WaitForSeconds(0.05f);
        }
    }

    // 캐릭터를 첫 지점, 둘째 지점 순서로 일정한 속도로 옮긴다
    private IEnumerator Walk(Transform player, Vector3 first, Vector3 second)
    {
        FirstPersonCamera view = player.GetComponentInChildren<FirstPersonCamera>();
        foreach (Vector3 point in new[] { first, second })
        {
            while ((player.position - point).sqrMagnitude > 0.0001f)
            {
                Vector3 step = point - player.position;
                if (view != null)
                {
                    view.TurnTowards(new Vector2(step.x, step.y), Time.deltaTime); // 걷는 방향을 바라본다
                }
                player.position = Vector3.MoveTowards(player.position, point, walkSpeed * Time.deltaTime);
                yield return null;
            }
        }

        // 다음 방은 북쪽을 바라보며 시작하므로, 도착하면 정면(북쪽)을 보게 맞춘다
        while (view != null && Mathf.Abs(Mathf.DeltaAngle(view.yaw, 90f)) > 0.5f)
        {
            view.TurnTowards(Vector2.up, Time.deltaTime);
            yield return null;
        }
    }

    private bool AllNear(Vector3[] points, float distance)
    {
        for (int i = 0; i < players.Length; i++)
        {
            if (Vector3.Distance(players[i].position, points[i]) > distance)
            {
                return false;
            }
        }
        return true;
    }

    private IEnumerator FadeIn()
    {
        float time = 0f;
        while (time < 0.8f)
        {
            time += Time.deltaTime;
            SetFade(1f - time / 0.8f);
            yield return null;
        }
        SetFade(0f);
    }

    private void SetFade(float alpha)
    {
        Color color = fadeImage.color;
        color.a = alpha;
        fadeImage.color = color;
        fadeImage.enabled = alpha > 0.001f;
    }
}
