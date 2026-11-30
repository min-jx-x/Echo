using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 가비지 컬렉터(GC) 스캔: 일정 간격으로 빨간 스캔선이 방을 아래에서 위로 훑고 지나간다
//  - 스캔선이 지나갈 때 "참조되지 않은 객체"(최근에 소리를 내지 않은 것)는 지워진다
//  - 플레이어: 선이 지나가는 순간 직전 referenceWindow 초 안에 손뼉을 쳤으면 "참조 중" → 살아남는다
//  - 버려진 물건(garbage): 선이 지나가면 빨간 파편으로 부서지며 실제로 사라진다 → GC 가 무엇을 하는지 눈으로 보여 준다
//  - 첫 스캔은 연습: 참조가 없어도 경고만 한다
// 실제 C# 의 GC 가 아무도 참조하지 않는 객체를 메모리에서 지우는 것을 게임 규칙으로 바꾼 것
public class GarbageCollector : MonoBehaviour
{
    public EchoSystem echo;
    public float firstScanDelay = 6f;    // 시작 후 첫 스캔까지 (독백을 읽는 동안)
    public float scanInterval = 11f;     // 스캔이 끝나고 다음 스캔까지
    public float countdown = 3f;         // 스캔 전 카운트다운
    public float scanSpeed = 3f;         // 스캔선 속도 (초당)
    public float referenceWindow = 2f;   // 선이 닿기 전 이 시간 안에 손뼉을 쳤으면 안전
    public float minY = -5.6f;
    public float maxY = 5.6f;
    public float halfWidth = 4.6f;
    public float centerX = 0f;           // 스캔 구역의 가운데 x (종합 맵: 구역마다 GC 하나)
    public bool zoned = false;           // true 면 플레이어가 이 구역 안에 있을 때만 경고하고 판정한다
    public bool respawnOnDelete = false; // true 면 지워져도 처음부터가 아니라 마지막 체크포인트로 돌아간다 (종합 맵)
    public bool dormant = false;         // true 면 깨어날 때(Rush)까지 쉰다 (종합 맵: 가운데 통로 GC)
    private static bool playerWarned;    // 첫 판정은 경고만: 여러 구역 GC 가 함께 쓴다
    private bool showingWarning;
    public float lineHeight = 2.4f;      // 스캔 "벽" 높이 (벽 높이 정도)
    public Color scanColor = new Color(1f, 0.25f, 0.25f);
    public Text warningText;
    public AudioClip warningClip;        // AI 로 만든 경고음
    public AudioClip deleteClip;         // 물건이 지워지는 소리
    public AudioClip confirmClip;        // "참조 확인" (스캔선을 손뼉으로 버텼을 때)
    public AudioClip playerDeleteClip;   // 플레이어가 지워지는 소리 (종합 맵: 구역 입구로 복구될 때)
    public GameObject[] garbage = new GameObject[0];
    public Transform[] drones = new Transform[0]; // GC 스캔 드론들 (스캔선 위에서 각자 자기 구역을 좌우로 훑는다)
    public float droneHeight = 1.5f;
    private EchoRevealable[] droneOutlines = new EchoRevealable[0];
    public bool foreshadow = false;      // 복선 모드 (스테이지 4): 클리어 직후 한 번 지나가며 물건만 지운다. 플레이어 판정 없음
    private bool foreshadowDone;
    public SensorBridge triggerBridge;   // 복선 모드: 이 다리가 놓이면 시작 (없으면 클리어할 때)
    public float foreshadowDelay = 1.5f; // 다리 연출이 끝나고 시작
    private float foreshadowStart = -1f;
    private float direction = 1f;        // +1 = 아래→위, -1 = 위→아래 (복선은 건너편에서 플레이어 쪽으로)

    private enum Phase { Waiting, Countdown, Scanning }
    private Phase phase = Phase.Waiting;
    private float phaseTime;
    private float scanY;
    private bool playerChecked;
    private AudioSource beep;
    private float nextBeepTime;
    private float nextRevealTime;
    private LineRenderer[] lines;
    private EchoRevealable[] revealables;
    private readonly float[] scanHeights = new float[3];
    private PlayerController player;
    private readonly List<GameObject> remainingGarbage = new List<GameObject>();
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        playerWarned = false;
    }

    // 플레이어가 이 구역 안에 있는지 (구역이 없으면 항상 true)
    private bool PlayerInZone()
    {
        if (!zoned) return true;
        if (player == null) return false;
        Vector2 p = player.transform.position;
        return Mathf.Abs(p.x - centerX) <= halfWidth && p.y >= minY - 0.3f && p.y <= maxY + 0.3f;
    }

    private void Start()
    {
        phaseTime = Time.time + firstScanDelay;
        beep = gameObject.AddComponent<AudioSource>();
        beep.spatialBlend = 0f; // 머릿속에서 울리는 시스템 소리 (방향 없음)
        beep.playOnAwake = false;
        beep.clip = warningClip;
        beep.volume = 0.45f;
        player = FindAnyObjectByType<PlayerController>();
        droneOutlines = new EchoRevealable[drones.Length];
        for (int i = 0; i < drones.Length; i++)
        {
            if (drones[i] != null) droneOutlines[i] = drones[i].GetComponent<EchoRevealable>();
        }
        revealables = FindObjectsByType<EchoRevealable>(FindObjectsSortMode.None);
        if (zoned)
        {
            // 구역 GC 는 자기 구역에 걸친 물체만 빨갛게 비춘다 (종합 맵 렉 줄이기: 5대가 맵 전체를 매번 훑지 않게)
            List<EchoRevealable> mine = new List<EchoRevealable>();
            foreach (EchoRevealable revealable in revealables)
            {
                MeshRenderer[] renderers = revealable.GetComponentsInChildren<MeshRenderer>(); // 윤곽선(LineRenderer)은 위치가 비어 있을 수 있어서 뺀다
                if (renderers.Length == 0) continue;
                Bounds bounds = renderers[0].bounds;
                foreach (MeshRenderer part in renderers) bounds.Encapsulate(part.bounds);
                if (bounds.max.x >= centerX - halfWidth && bounds.min.x <= centerX + halfWidth
                    && bounds.max.y >= minY && bounds.min.y <= maxY)
                {
                    mine.Add(revealable);
                }
            }
            revealables = mine.ToArray();
        }
        remainingGarbage.AddRange(garbage);

        // 스캔선: 바닥, 가운데, 위 세 줄 + 양 끝 세로선 → 빨간 "스캔 벽"
        lines = new LineRenderer[3];
        for (int i = 0; i < lines.Length; i++)
        {
            GameObject lineObject = new GameObject("GC Scan Line");
            lineObject.transform.SetParent(transform, false);
            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = echo != null ? echo.beamMaterial : null;
            line.useWorldSpace = true;
            line.widthMultiplier = i == 0 ? 0.045f : 0.02f; // 위쪽 선은 가늘고 옅게 (빨간 벽 전체가 밀려오는 압박감을 줄인다)
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 2;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Color c = scanColor;
            c.a = i == 0 ? 1f : 0.22f;
            block.SetColor(BaseColorId, c);
            line.SetPropertyBlock(block);
            line.enabled = false;
            lines[i] = line;
        }
        SetWarning(false, 0f, "");
    }

    // 작성자 서명 (SoundLock) 동안: 스캔은 멈추고(지우지 않는다), 드론들이 서명하는 곳으로 천천히 모여든다
    // 서명이 맞으면 ShutDown: 내가 심어 둔 보안 장치가 작성자를 알아보고 꺼진다 (빛이 꺼지며 바닥으로 떨어진다)
    public static bool Paused;
    public static bool Converging;
    public static bool ShutDown;
    public static Vector2 ConvergePoint;
    private static int nextSlot;
    public static AudioClip ShutdownClip; // 드론 하나가 꺼질 때 나는 전원 차단음 (SoundLock 이 넘겨준다)
    private bool[] offPlayed;          // 모여든 드론이 서는 자리 번호 (좌우 번갈아)
    private int[] slots;
    public static void BeginConverge(Vector2 point)
    {
        Paused = true;
        Converging = true;
        ShutDown = false;
        ConvergePoint = point;
        nextSlot = 0;
    }
    private float shutdownStart = -1f;

    private void OnDestroy()
    {
        Paused = false;
        Converging = false;
        ShutDown = false;
    }

    private void UpdateSecurityDrones()
    {
        if (Converging) Ambience.tension = 0.6f; // 모여드는 동안 서버실 웅웅 소리가 커진다
        for (int i = 0; i < drones.Length; i++)
        {
            Transform drone = drones[i];
            if (drone == null) continue;
            Vector3 p = drone.position;
            // 서명하는 동안 드론들이 바로 옆에 모여서 비행음이 너무 시끄럽다 → 작게. 꺼질 때는 서서히 사라진다
            AudioSource hum = drone.GetComponent<AudioSource>();
            if (hum != null)
            {
                float targetVolume = ShutDown ? 0f : 0.18f;
                hum.volume = Mathf.MoveTowards(hum.volume, targetVolume, (ShutDown ? 0.5f : 1.5f) * Time.deltaTime);
            }
            if (ShutDown)
            {
                if (shutdownStart < 0f) shutdownStart = Time.time;
                float k = Mathf.Clamp01((Time.time - shutdownStart - i * 0.12f) / 0.9f);
                if (offPlayed == null || offPlayed.Length != drones.Length) offPlayed = new bool[drones.Length];
                if (k > 0f && !offPlayed[i] && p.y > -15f)
                {
                    offPlayed[i] = true; // 드론마다 조금씩 늦게 "툭" 꺼진다 (작게)
                    if (ShutdownClip != null) AudioSource.PlayClipAtPoint(ShutdownClip, drone.position, 0.4f);
                }
                if (p.y < -15f) continue; // 방 밖에 숨어 있던 드론은 그대로
                p.z = Mathf.Lerp(p.z, -0.12f, k * k);   // 힘이 빠져 바닥으로 (-Z 가 위)
                drone.position = p;
                drone.rotation = Quaternion.Slerp(drone.rotation, Quaternion.Euler(35f, 0f, 20f), k * 0.1f);
                if (droneOutlines[i] != null && k < 1f && Random.value < 0.3f)
                    droneOutlines[i].Reveal(drone.position, new Color(0.5f, 0.55f, 0.6f), 1.5f, 0.3f, 0.6f * (1f - k)); // 깜빡이며 꺼진다
                continue;
            }
            if (!Converging) continue;
            if (p.y < -15f) p = new Vector3(centerX, (minY + maxY) * 0.5f, -droneHeight); // 쉬고 있던 드론은 자기 구역 가운데에서 깨어난다
            if (slots == null || slots.Length != drones.Length)
            {
                slots = new int[drones.Length];
                for (int k = 0; k < slots.Length; k++) slots[k] = nextSlot++;
            }
            // 서명하는 플레이어의 등 뒤(남쪽 통로)에 반원으로 모여 플레이어를 노려본다
            //  서명하는 동안에는 드론 소리로만 다가오는 게 느껴지고, 서명이 맞으면 시점이 뒤로 돌아 꺼지는 걸 본다
            int slot = slots[i];
            float side = slot % 2 == 0 ? -1f : 1f;
            int rank = slot / 2;
            float bob = Mathf.Sin(Time.time * 2.2f + slot) * 0.06f;
            Vector3 target = new Vector3(ConvergePoint.x + side * (0.7f + rank * 0.85f), ConvergePoint.y - 3.3f + rank * 0.35f, -(1.45f + rank * 0.18f) + bob);
            drone.position = Vector3.MoveTowards(p, target, 3.2f * Time.deltaTime);
            Vector3 look = new Vector3(0f, 1f, 0f); // 북쪽(서명하는 플레이어 쪽)을 본다
            drone.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg - 90f);
            if (droneOutlines[i] != null) droneOutlines[i].Reveal(drone.position, scanColor, 1.5f, 0.3f, 0.8f);
        }
    }

    private void Update()
    {
        if (Paused)
        {
            ShowLines(false);
            SetWarning(false, 0f, "");
            UpdateSecurityDrones();
            return;
        }
        GameManager manager = GameManager.instance;
        if (foreshadow)
        {
            if (manager == null || echo == null) return;
            bool ready = triggerBridge != null ? triggerBridge.IsPlaced : manager.isCleared;
            if (ready && foreshadowStart < 0f)
            {
                foreshadowStart = Time.time + foreshadowDelay;
            }
            if (phase != Phase.Scanning && !foreshadowDone && foreshadowStart >= 0f && Time.time >= foreshadowStart)
            {
                foreshadowDone = true;
                phase = Phase.Scanning;
                direction = -1f;
                scanY = maxY;
                playerChecked = true; // 판정하지 않는다
                ShowLines(true);
                manager.ShowNotice("[GC] 활성화 중...", scanColor);
                if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.4f, 0.6f);
            }
            if (phase == Phase.Scanning) Scan();
            return;
        }
        if (dormant || echo == null || manager == null || manager.isCleared || manager.isGameOver)
        {
            SetWarning(false, 0f, "");
            ShowLines(false);
            return;
        }

        switch (phase)
        {
            case Phase.Waiting:
                if (Time.time >= phaseTime)
                {
                    StartCountdown(countdown);
                }
                break;

            case Phase.Countdown:
                float remain = phaseTime - Time.time;
                if (PlayerInZone())
                {
                    SetWarning(true, 0.4f, "[GC] 스캔 " + Mathf.CeilToInt(Mathf.Max(remain, 0.01f)) + (!playerWarned ? "\n빨간 선이 지나갈 때 손뼉" : ""));
                    Beep(0.5f);
                }
                else
                {
                    SetWarning(false, 0f, "");
                }
                if (remain <= 0f)
                {
                    phase = Phase.Scanning;
                    scanY = minY;
                    playerChecked = false;
                    ShowLines(true);
                }
                break;

            case Phase.Scanning:
                Scan();
                break;
        }
    }

    private void Scan()
    {
        scanY += direction * scanSpeed * Time.deltaTime;
        float playerY = player != null ? player.transform.position.y : 0f;
        float distance = playerY - scanY;
        float danger = Mathf.Clamp01(1f - distance / 3f);
        bool referenced = Time.time - echo.LastClapTime <= referenceWindow;
        string state = referenced ? "<color=#7dff9a>참조 중</color>" : "<color=#ff6b6b>참조 없음</color>";
        bool inZone = PlayerInZone();
        bool watching = !playerChecked && inZone;
        SetWarning(watching, watching ? danger : 0f, "[GC] " + state);
        if (watching) Beep(Mathf.Lerp(0.6f, 0.3f, danger)); // 너무 빠르게 연타하지 않게 (귀가 아프다는 피드백)

        // 드론: 스캔선 위에서 좌우로 훑으며 진행 방향을 바라본다. 빨갛게 빛나서 어둠 속에서도 보인다
        // 드론들: 방 폭을 대수만큼 나눠 각자 자기 구역 위를 좌우로 훑는다 (서로 박자가 조금씩 다르다)
        int count = drones.Length;
        for (int i = 0; i < count; i++)
        {
            Transform drone = drones[i];
            if (drone == null) continue;
            float lane = (halfWidth * 2f) / count;
            float center = centerX - halfWidth + lane * (i + 0.5f);
            float phase = Time.time * (1.5f + 0.25f * i) + i * 2.1f;
            float sweep = center + Mathf.Sin(phase) * (lane * 0.5f - 0.6f);
            float lag = (i % 2 == 0 ? 0f : -0.35f) * direction; // 가운데 드론은 살짝 뒤에서 (일렬로 겹쳐 보이지 않게)
            drone.position = new Vector3(sweep, scanY + lag, -droneHeight - 0.15f * (i % 2) + Mathf.Sin(phase * 2.5f) * 0.06f);
            drone.rotation = Quaternion.Euler(0f, 0f, direction > 0f ? 0f : 180f) * Quaternion.Euler(Mathf.Cos(phase) * 8f, 0f, 0f);
            if (droneOutlines[i] != null) droneOutlines[i].Reveal(drone.position, scanColor, 1.5f, 0.3f, 1f);
        }

        // 스캔선 위치
        scanHeights[0] = -0.03f; scanHeights[1] = -lineHeight * 0.5f; scanHeights[2] = -lineHeight;
        float[] heights = scanHeights; // 매 프레임 새 배열을 만들지 않게 재사용
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].SetPosition(0, new Vector3(centerX - halfWidth, scanY, heights[i]));
            lines[i].SetPosition(1, new Vector3(centerX + halfWidth, scanY, heights[i]));
        }

        // 스캔선이 지나가는 자리의 벽과 바닥이 빨갛게 드러난다 (0.1초마다)
        if (Time.time >= nextRevealTime)
        {
            nextRevealTime = Time.time + 0.1f;
            foreach (EchoRevealable revealable in revealables)
            {
                if (revealable == null) continue;
                for (float x = centerX - halfWidth + 0.6f; x <= centerX + halfWidth - 0.59f; x += 2f)
                {
                    revealable.Reveal(new Vector2(x, scanY), scanColor, 0.5f, 1.2f, 0.4f);
                }
            }
        }

        // 버려진 물건: 선이 지나가면 지워진다
        for (int i = remainingGarbage.Count - 1; i >= 0; i--)
        {
            GameObject item = remainingGarbage[i];
            if (item == null || (direction > 0f ? item.transform.position.y > scanY : item.transform.position.y < scanY)
                || Mathf.Abs(item.transform.position.x - centerX) > halfWidth)
            {
                continue;
            }
            remainingGarbage.RemoveAt(i);
            DeleteGarbage(item);
        }

        // 플레이어 판정
        if (!playerChecked && player != null && scanY >= playerY)
        {
            playerChecked = true;
            if (!inZone)
            {
                // 다른 구역(또는 가운데 통로)에 있다: 판정하지 않는다
            }
            else if (referenced)
            {
                GameManager.instance.ShowNotice("[GC] 참조 확인", new Color(0.45f, 1f, 0.6f));
                Sfx.Play(confirmClip, 0.5f);
                playerWarned = true;
            }
            else if (!playerWarned)
            {
                playerWarned = true;
                GameManager.instance.ShowNotice("[GC] 경고: 다음엔 삭제된다", scanColor);
                if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.4f, 0.8f);
                FirstPersonCamera.Shake(0.8f, 0.3f);
            }
            else if (respawnOnDelete)
            {
                // 렌더링이 깨지며 지워진다 (화면은 크게, 소리는 작게). 암전 순간에 구역 입구로 옮겨진다
                DeleteEffect.Play("[GC] 참조 없음  →  삭제");
                player.Respawn("", playerDeleteClip, 0.45f, 0.45f);
            }
            else
            {
                GameManager.instance.GameOver("[GC] 삭제되었다");
                return;
            }
        }

        if (direction > 0f ? scanY >= maxY : scanY <= minY)
        {
            phase = Phase.Waiting;
            phaseTime = Time.time + scanInterval;
            ShowLines(false);
            SetWarning(false, 0f, "");
            foreach (Transform drone in drones)
            {
                if (drone != null) drone.position = new Vector3(0f, -20f, 0f); // 방 밖으로
            }
        }
    }

    private void DeleteGarbage(GameObject item)
    {
        Bounds bounds = new Bounds(item.transform.position, Vector3.one * 0.5f);
        bool has = false;
        foreach (Renderer part in item.GetComponentsInChildren<Renderer>())
        {
            if (!has) { bounds = part.bounds; has = true; }
            else bounds.Encapsulate(part.bounds);
        }
        echo.Flash(item.transform.position, 0.8f, scanColor, 1.5f);
        GlassShard.Burst(bounds, item.transform.position, echo.beamMaterial, scanColor, 22);
        if (deleteClip != null) AudioSource.PlayClipAtPoint(deleteClip, item.transform.position);
        GameManager.instance.ShowNotice("[GC] 삭제됨: " + item.name, scanColor);
        item.SetActive(false);
    }

    // 가짜 코어가 호출: 곧바로 스캔이 시작된다 (과부하로 손뼉을 못 치는 동안 선이 다가온다)
    public void Corrupt(float delay)
    {
        if (phase == Phase.Scanning)
        {
            return;
        }
        playerWarned = true; // 가짜 코어를 밟았으면 경고 없이 바로 판정
        StartCountdown(Mathf.Max(delay, 1f));
    }

    // 마지막 몰아붙이기 (FinalRush 가 호출): 깨어나고, 간격을 줄이고, 곧바로 다음 스캔을 시작한다
    public void Rush(float interval, float delay)
    {
        dormant = false;
        scanInterval = interval;
        playerWarned = true;
        if (phase != Phase.Scanning)
        {
            StartCountdown(delay);
        }
    }

    private void StartCountdown(float seconds)
    {
        phase = Phase.Countdown;
        phaseTime = Time.time + seconds;
    }

    private void Beep(float interval)
    {
        if (Time.time >= nextBeepTime && beep.clip != null)
        {
            beep.Play();
            nextBeepTime = Time.time + interval;
        }
    }

    private void ShowLines(bool on)
    {
        if (lines == null) return;
        foreach (LineRenderer line in lines)
        {
            line.enabled = on;
        }
    }

    private void SetWarning(bool on, float danger, string message)
    {
        // 여러 구역 GC 가 같은 경고 글자를 쓴다: 내가 켜 둔 적이 없으면 끄지 않는다 (다른 구역의 경고를 지우지 않게)
        if (!on && !showingWarning) return;
        showingWarning = on;
        if (warningText != null)
        {
            warningText.gameObject.SetActive(on);
            warningText.text = message;
        }
        Ambience.tension = danger; // 화면 지지직 대신 배경음이 커지는 것으로 긴장감 (정신없다는 피드백)
    }
}
