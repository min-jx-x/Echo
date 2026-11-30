using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 에코로케이션 (한 세계에 하나)
// 소리를 내면 음파 줄기들이 원형으로 퍼져 나가고, 단단한 물체(벽, 닫힌 문)에 부딪히면 반사된다
// 음파가 지나간 자리와 부딪힌 자리의 윤곽(EchoRevealable)이 잠깐 빛나서, 완전한 어둠 속에서도 주변 모양을 알 수 있게 한다
//  - 벽: 파랑 / 노란 문: 그 문의 색 / 출구: 초록 / 구덩이: 빨강
public class EchoSystem : MonoBehaviour
{
    // 손뼉(Space / 클릭): 넓게, 천천히 퍼진다 → 가까운 곳부터 먼 곳까지 차례로 드러난다
    public int rayCount = 72;           // 한 번에 퍼지는 음파 줄기 수 (많을수록 먼 곳도 촘촘하게 보인다)
    public float speed = 6f;            // 음파 속력 (느릴수록 퍼져 나가는 모습이 잘 보인다)
    public float lifetime = 2f;         // 음파가 살아 있는 시간 (속력 x 시간 = 닿는 거리, 약 12칸)
    public int maxBounces = 2;          // 최대 반사 횟수
    public float cooldown = 0.8f;       // 플레이어가 연속으로 소리를 낼 수 있는 간격
    public static event System.Action<SoundFrequency> PlayerSound; // 플레이어가 소리를 낼 때마다 (소리 종류)
    public float dotSpacing = 0.12f;    // 지나간 자리의 바닥을 드러내는 간격

    // 발소리: 걸을 때 자동으로 나는 작은 소리 (바로 주변만 보인다)
    public int footstepRays = 12;
    public float footstepSpeed = 4f;        // 발소리는 느리고 짧게 퍼진다
    public float footstepLifetime = 0.35f;  // 속력 x 시간 = 약 1.4칸 (스테이지가 뒤로 갈수록 짧게)
    public int footstepBounces = 0;         // 발소리는 벽에 튕기지 않는다 (발밑만 보이게)

    // 점이 남아 있는 시간 (길수록 벽 모양을 기억하기 쉽다)
    public float wallDotLife = 1.6f;     // 소리가 닿은 형태가 남아 있는 시간

    // 표현 방식: 소리가 닿은 벽·바닥·장치의 "형태"가 빛났다가 사라진다 (EchoRevealable)
    public EchoRevealable floor;         // 이 세계의 바닥 (조각으로 나뉘어 있다)
    public EchoRevealable ceiling;       // 천장 (바닥과 같이, 소리가 지나가는 자리 위쪽이 드러난다)
    public Color floorColor = new Color(0.25f, 0.32f, 0.5f);
    public float wallRevealRadius = 0.5f;  // 벽에 닿은 지점에서 이 반경 안의 벽 조각만 드러난다
    public float floorRevealRadius = 0.4f; // 소리가 지나간 바로 그 자리의 바닥 조각만 드러난다
    public float reflectedBrightness = 0.35f; // 튕겨 돌아온 소리가 벽을 비추는 밝기 (처음 소리 = 1)

    // 음파 동결: 손뼉 소리가 퍼지는 도중 우클릭하면 그 자리에 발판이 생긴다
    public Material frozenMaterial;        // 굳은 소리 발판 재질 (빌더가 지정)
    public float freezeDuration = 6f;      // 발판이 버티는 시간
    public float freezeTileSize = 0.9f;    // 발판 한 장의 크기
    public Color frozenColor = new Color(0.4f, 0.9f, 1f);

    // 주파수 조절 (스테이지 4부터): 마우스 휠 / 1·2·3 키
    public bool allowFrequency = false;    // 이 스테이지에서 주파수를 바꿀 수 있는지 (빌더가 켠다)
    public SoundFrequency frequency = SoundFrequency.Mid;
    public Text frequencyText;             // 화면 아래 "주파수: 중음" 표시
    public float lowSpeed = 4f;            // 저음: 느리고 오래 간다 (약 12칸), 얇은 벽 통과
    public float lowLifetime = 3f;
    public float highSpeed = 9f;           // 고음: 빠르고 짧다 (약 6칸), 유리를 깬다
    public float highLifetime = 0.7f;
    // 주파수 색 = 4스테이지 센서 색 (주황 저음, 파랑 중음, 흰색 고음). 동심원, 화면 테두리, 주파수 표시에 같이 쓴다
    public Color lowColor = new Color(1f, 0.6f, 0.3f);
    public Color midColor = new Color(0.4f, 0.75f, 1f);
    public Color highColor = new Color(0.9f, 1f, 1f);
    public Image[] frequencyFrame;         // 화면 가장자리 테두리 (주파수 색으로 은은하게)

    // 과부하: 손뼉을 연달아 치면 렌더러에 부하가 쌓이고, 가득 차면 잠깐 아무 소리도 낼 수 없다 (발소리 포함)
    public bool useOverload = false;     // 빌더가 스테이지 1부터 켠다
    public float heatPerClap = 0.25f;    // 손뼉 한 번에 쌓이는 부하 (4번 연속이면 가득)
    public float heatDecay = 0.15f;      // 1초에 식는 양
    public float overloadDuration = 1.5f; // 과부하: 이 시간 동안 손뼉을 못 친다 (발소리는 된다). 화면은 글리치로 일그러진다
    public Image heatFill;               // 화면 아래 부하 게이지 (가로 길이 = 부하)
    private float heat;
    private float overloadUntil = -999f;
    public bool IsOverloaded { get { return Time.time < overloadUntil; } }

    // 굳히기 횟수 제한 (-1 이면 무제한). 떨어지면 다시 채워진다
    public int freezeCharges = -1;
    public bool allowFreeze = false;
    public Rect[] freezeAreas = new Rect[0]; // 비어 있지 않으면 이 영역 안의 소리만 굳는다 (종합 맵: 굳은 소리 구역만)
    private int clapId;                    // 몇 번째 손뼉인지 (물체 반향음이 손뼉마다 한 번씩만 울리게)       // 소리 굳히기를 쓸 수 있는 스테이지인지 (빌더가 스테이지 2 에서만 켠다)
    private int freezeLeft;

    // 소리 파일 (AI 로 만든 효과음. 빌더가 Assets/Audio 에서 찾아 연결한다. 없으면 소리 없이 동작)
    public AudioClip clapClip;
    public AudioClip humClip; // (이름은 예전 그대로) 낮은 소리 = 발 구르기 "쿵"  /              // 4단계 저음: 허밍 "음~" (손뼉이 어떻게 저음이 되냐는 피드백 → 실제로 다른 소리를 낸다)
    public AudioClip whistleClip; // 높은 소리 = 손가락 튕기기 "딱"  /          // 4단계 고음: 휘파람
    public AudioClip footstepClip;
    public AudioClip overloadClip;   // 과부하 (AI 효과음)
    public AudioClip freezeClip;     // 소리 굳히기 (AI 효과음)
    public float footstepVolume = 0.35f;
    private AudioSource voice; // 플레이어가 내는 소리 (머릿속 기준이라 2D)

    // 마지막으로 손뼉을 친 시각 (GarbageCollector 가 읽는다)
    public float LastClapTime { get { return lastPlayerEchoTime; } }

    // 반사판이 꺾은 소리의 길을 보여 주는 빛줄기 (SoundBeam)
    public Material beamMaterial;
    public Color beamColor = new Color(0.75f, 0.9f, 1f);

    // 손뼉을 칠 때 발밑에 퍼지는 동심원 (연출)
    public Material rippleMaterial;     // 빌더가 지정 (스스로 빛나는 반투명 재질)
    public int rippleRings = 3;

    public Color waveColor = new Color(0.70f, 0.80f, 1.00f, 0.5f);
    public Color wallColor = new Color(0.90f, 0.95f, 1.00f, 1f);
    public Color exitColor = new Color(0.40f, 1.00f, 0.55f, 1f);
    public Color pitColor = new Color(1.00f, 0.30f, 0.30f, 1f);

    // 음파 줄기 하나 (게임 오브젝트가 아니라 데이터만 가진다)
    private struct Wave
    {
        public Vector2 origin;      // 소리가 처음 난 위치
        public Vector2 position;
        public Vector2 direction;
        public float life;
        public float travelled; // 마지막으로 점을 찍은 뒤 이동한 거리
        public int bounces;     // 남은 반사 횟수
        public float speed;     // 이 줄기의 속력 (손뼉과 발소리가 다르다)
        public int reflections;   // 반사판을 연속으로 거친 횟수 (다른 벽에 튕기면 0 으로)
        public bool bounced;      // 한 번이라도 튕겨 돌아온 소리인지 (파도 표현: 튕긴 소리는 약하게, 바닥은 안 그린다)
        public SoundFrequency frequency; // 소리의 높낮이
        public bool strong;     // 일부러 낸 큰 소리인지 (발소리는 false) → 센서·유리·굳히기는 이 소리에만 반응
    }

    // 점이 그려지는 높이: 바닥 위 / 벽의 중간쯤

    private readonly List<Wave> waves = new List<Wave>();
    private readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[8];
    // 바닥 위 물체 찾기: 매번 새 배열을 만들지 않게 재사용 (소리 한 걸음마다 불려서 GC 렉의 원인이었다)
    private readonly List<Collider2D> pointHits = new List<Collider2D>(16);
    private ContactFilter2D pointFilter;
    private ContactFilter2D solidFilter;
    private float lastPlayerEchoTime = -999f;

    private void Awake()
    {

        // 트리거(출구, 구덩이, 스위치)는 통과하고 단단한 콜라이더에만 반사되도록 한다
        solidFilter = new ContactFilter2D();
        solidFilter.useTriggers = false;

        // OverlapPointAll 과 같은 조건 (기본 레이어, 트리거 포함 여부는 프로젝트 설정대로)
        pointFilter = new ContactFilter2D();
        pointFilter.useTriggers = Physics2D.queriesHitTriggers;
        pointFilter.SetLayerMask(Physics2D.DefaultRaycastLayers);

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
    }

    private void PlayVoice(AudioClip clip, float volume, float pitch)
    {
        if (clip == null)
        {
            return;
        }
        voice.pitch = pitch * Random.Range(0.95f, 1.05f); // 매번 똑같이 들리지 않게 살짝 흔든다
        voice.PlayOneShot(clip, volume);
    }

    // 플레이어가 Space 로 소리를 낼 때 (쿨타임 적용)
    public bool TryEmitFromPlayer(Vector2 origin)
    {
        if (Time.time - lastPlayerEchoTime < cooldown)
        {
            return false;
        }
        if (useOverload && IsOverloaded)
        {
            if (GameManager.instance != null) GameManager.instance.ShowNotice("[OVERLOAD] 렌더러 복구 중...");
            return false;
        }

        lastPlayerEchoTime = Time.time;
        if (useOverload)
        {
            heat += heatPerClap;
            if (heat >= 0.999f)
            {
                ForceOverload();
            }
        }
        SoundCore.DuckAll(); // 내 손뼉 소리에 코어 소리가 잠깐 묻힌다
        clapId++;
        MusicPlayer.Duck(); // 손뼉 메아리가 잘 들리게 음악을 잠깐 줄인다
        PlaytestLog.Clap();
        SpawnRipple(origin);
        SoundFrequency current = allowFrequency ? frequency : SoundFrequency.Mid;
        if (current == SoundFrequency.Low && humClip != null) PlayVoice(humClip, 1f, 1f);
        else if (current == SoundFrequency.High && whistleClip != null) PlayVoice(whistleClip, 1f, 1f);
        else PlayVoice(clapClip, 1f, current == SoundFrequency.Low ? 0.7f : current == SoundFrequency.High ? 1.5f : 1f);
        if (FirstPersonHands.instance != null)
        {
            // 1인칭 손 동작 (손뼉 / 손가락 튕기기 / 발 구르기는 화면 쿵). 손 윤곽은 지금 소리 색으로 빛난다
            Color handColor = current == SoundFrequency.Low ? lowColor : current == SoundFrequency.High ? highColor : midColor;
            FirstPersonHands.instance.Play(current, handColor);
        }
        switch (current)
        {
            case SoundFrequency.Low:
                Emit(origin, rayCount, lowLifetime, true, lowSpeed, 1, SoundFrequency.Low);
                break;
            case SoundFrequency.High:
                Emit(origin, rayCount, highLifetime, true, highSpeed, 1, SoundFrequency.High);
                break;
            default:
                Emit(origin, rayCount, lifetime, true);
                break;
        }
        {
            float reachSpeed = current == SoundFrequency.Low ? lowSpeed : current == SoundFrequency.High ? highSpeed : speed;
            float reachLife = current == SoundFrequency.Low ? lowLifetime : current == SoundFrequency.High ? highLifetime : lifetime;
            AssistDirectHits(origin, current, reachSpeed, reachLife);
        }
        if (PlayerSound != null) PlayerSound(current); // 소리 잠금(SoundLock)이 듣는다
        return true;
    }

    private void SpawnRipple(Vector2 origin)
    {
        if (rippleMaterial == null)
        {
            return;
        }
        SoundFrequency current = allowFrequency ? frequency : SoundFrequency.Mid;
        Color color = current == SoundFrequency.Low ? lowColor : current == SoundFrequency.High ? highColor : midColor;
        float rippleSpeed = current == SoundFrequency.Low ? lowSpeed : current == SoundFrequency.High ? highSpeed : speed;
        EchoRipple.Spawn(origin, rippleMaterial, color, rippleSpeed, rippleRings);
    }

    // 번쩍: point 주변 radius 안의 모든 윤곽을 color 로 한 번에 켠다 (유리 파괴, 센서 정답, 스테이지 클리어 연출)
    // ownColor = true 이면 각 물체의 원래 색(Tint)으로 켠다 (보라 칸막이는 보라, 유리는 하늘색)
    public void Flash(Vector2 point, float radius, Color color, float duration, float strength = 1f, bool ownColor = false)
    {
        for (int k = EchoRevealable.All.Count - 1; k >= 0; k--)
        {
            EchoRevealable revealable = EchoRevealable.All[k];
            if (revealable == null || !revealable.gameObject.activeInHierarchy) continue;
            Color c = color;
            if (ownColor)
            {
                Tint tint = revealable.GetComponent<Tint>();
                if (tint != null) c = tint.Color;
            }
            revealable.Reveal(point, c, radius, duration, strength);
        }
    }

    // 보상 파동: 데이터를 얻으면 공짜로 크고 빠른 소리가 방 전체를 비춘다 (과부하 열 없음, 센서는 작동시키지 않음)
    public void RewardPulse(Vector2 origin)
    {
        Emit(origin, 120, 1.8f, false, 12f, 2);
        if (rippleMaterial != null)
        {
            EchoRipple.Spawn(origin, rippleMaterial, new Color(0.45f, 1f, 0.6f), 12f, 4);
        }
    }

    // 과부하 시작 (손뼉을 너무 많이 쳤거나, 가짜 코어를 밟았을 때)
    public void ForceOverload()
    {
        heat = 1f;
        overloadUntil = Time.time + overloadDuration;
        Sfx.Play(overloadClip);
        if (GameManager.instance != null) GameManager.instance.ShowNotice("[OVERLOAD] 에코 렌더러 과부하: 잠시 손뼉을 칠 수 없다");
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(overloadDuration, 0.8f); // 암흑 대신 지지직 글리치
    }

    private void UpdateHeat()
    {
        if (!useOverload)
        {
            if (heatFill != null) heatFill.transform.parent.gameObject.SetActive(false);
            return;
        }

        if (IsOverloaded)
        {
            heat = (overloadUntil - Time.time) / overloadDuration; // 과부하 중에는 게이지가 천천히 비워진다 (복구 진행)
        }
        else
        {
            heat = Mathf.Max(0f, heat - heatDecay * Time.deltaTime);
        }

        if (heatFill != null)
        {
            // 평소(부하 거의 없음)에는 숨긴다: 연타할 때만 나타난다 (화면이 복잡하다는 피드백)
            heatFill.transform.parent.gameObject.SetActive(IsOverloaded || heat > 0.3f);
            heatFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(heat), 1f, 1f);
            Color color = Color.Lerp(new Color(0.6f, 0.75f, 1f, 0.7f), new Color(1f, 0.3f, 0.3f, 0.9f), heat);
            if (IsOverloaded && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f)
            {
                color.a = 0.2f; // 과부하 중에는 깜빡인다
            }
            heatFill.color = color;
        }
    }

    // 떨어지면 굳히기 횟수를 다시 채운다 (PlayerController.Fall 이 호출)
    public void RefillFreeze()
    {
        freezeLeft = freezeCharges;
    }

    // 마우스 휠로 주파수를 한 단계 올리거나(+1) 내린다(-1)
    public void ShiftFrequency(int direction)
    {
        if (!allowFrequency)
        {
            return;
        }
        int next = Mathf.Clamp((int)frequency + direction, 0, 2);
        SetFrequency((SoundFrequency)next);
    }

    public void SetFrequency(SoundFrequency next)
    {
        if (!allowFrequency)
        {
            return;
        }
        frequency = next;
        UpdateFrequencyText();
    }

    private void Start()
    {
        UpdateFrequencyText();
        freezeLeft = freezeCharges;

        // 소리를 받는 장치(반사판, 유리, 센서)의 콜라이더를 모아 둔다 (AssistDirectHits 용)
        targets.Clear();
        foreach (SoundReflector r in FindObjectsByType<SoundReflector>(FindObjectsSortMode.None)) targets.AddRange(r.GetComponents<Collider2D>());
        foreach (GlassPanel g in FindObjectsByType<GlassPanel>(FindObjectsSortMode.None)) targets.AddRange(g.GetComponents<Collider2D>());
        foreach (SoundSensor x in FindObjectsByType<SoundSensor>(FindObjectsSortMode.None)) targets.AddRange(x.GetComponents<Collider2D>());
    }

    // ── 장치 판정 보정 ─────────────────────────────────────────
    // 음파는 72줄기라 멀리 갈수록 줄기 사이가 벌어져서(10칸이면 약 0.9칸) 서 있는 위치에 따라
    // 얇은 반사판·유리 사이로 줄기가 빠져나가 "맞게 했는데 반응이 없는" 일이 있었다 (버그처럼 보인다는 피드백)
    // → 손뼉을 칠 때 장치가 소리 닿는 거리 안에 있고 사이를 막는 벽이 없으면, 줄기와 상관없이
    //   음파가 그 장치에 도착하는 시간(거리 / 속력)에 맞춰 "맞았다"고 알려 준다. 너무 멀면 멀다고 알려 준다
    private struct PendingHit
    {
        public Collider2D target;
        public float time;
        public Vector2 point;
        public SoundFrequency frequency;
    }
    private readonly List<Collider2D> targets = new List<Collider2D>();
    private readonly List<PendingHit> pendingHits = new List<PendingHit>();
    private float nextFarHintTime;

    private void AssistDirectHits(Vector2 origin, SoundFrequency waveFrequency, float waveSpeed, float waveLife)
    {
        float reach = waveSpeed * waveLife;
        Collider2D farTarget = null;
        for (int t = 0; t < targets.Count; t++)
        {
            Collider2D target = targets[t];
            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;

            SoundReflector reflector = target.GetComponent<SoundReflector>();
            if (reflector != null && (reflector.IsDone || reflector.feeder != null)) continue; // 앞 반사판이 있는 반사판은 꺾여 온 소리만 받는다
            SoundSensor sensor = target.GetComponent<SoundSensor>();
            if (sensor != null && sensor.IsActivated) continue;

            Vector2 point;
            if (!CanHear(origin, target, waveFrequency, out point)) continue;
            float distance = Vector2.Distance(origin, point);
            if (distance > reach + 0.3f)
            {
                // 손가락 튕기기로 유리를 노렸는데 조금 모자란 경우만 알려 준다 (그냥 돌아다니며 칠 때 뜨지 않게)
                if (waveFrequency == SoundFrequency.High && distance < reach * 1.6f && target.GetComponent<GlassPanel>() != null) farTarget = target;
                continue;
            }

            PendingHit pending = new PendingHit();
            pending.target = target;
            pending.time = Time.time + distance / Mathf.Max(0.1f, waveSpeed);
            pending.point = point;
            pending.frequency = waveFrequency;
            pendingHits.Add(pending);
        }

        if (farTarget != null && Time.time >= nextFarHintTime)
        {
            nextFarHintTime = Time.time + 3f;
            WorldTag.Show(farTarget.transform, "유리", "소리가 여기까지 오지 못했다", new Color(0.85f, 1f, 1f));
        }
    }

    // origin 에서 target 까지 막힘 없이 소리가 갈 수 있는지 (가장 가까운 점, 가운데, 양 끝 쪽을 차례로 본다)
    private bool CanHear(Vector2 origin, Collider2D target, SoundFrequency waveFrequency, out Vector2 point)
    {
        Bounds b = target.bounds;
        Vector2 closest = target.ClosestPoint(origin);
        Vector2 center = b.center;
        Vector2 side = Vector2.Perpendicular((center - origin).normalized) * Mathf.Min(b.extents.x, b.extents.y) * 0.8f;
        Vector2 sideMax = Vector2.Perpendicular((center - origin).normalized) * Mathf.Max(b.extents.x, b.extents.y) * 0.8f;
        Vector2[] samples = sampleBuffer;
        samples[0] = closest; samples[1] = center; samples[2] = center + sideMax; samples[3] = center - sideMax; samples[4] = center + side;
        for (int i = 0; i < samples.Length; i++)
        {
            Vector2 to = samples[i] - origin;
            float distance = to.magnitude;
            if (distance < 0.05f) { point = samples[i]; return true; }
            RaycastHit2D hit;
            if (FindSolidHit(origin, to / distance, distance + 0.2f, waveFrequency, out hit) && hit.collider == target)
            {
                point = hit.point;
                return true;
            }
        }
        point = closest;
        return false;
    }
    private readonly Vector2[] sampleBuffer = new Vector2[5];

    private void UpdatePendingHits()
    {
        for (int i = pendingHits.Count - 1; i >= 0; i--)
        {
            PendingHit pending = pendingHits[i];
            if (Time.time < pending.time) continue;
            pendingHits.RemoveAt(i);
            Collider2D target = pending.target;
            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;

            SoundReflector reflector = target.GetComponent<SoundReflector>();
            if (reflector != null)
            {
                if (!reflector.IsDone && Time.time - reflector.lastBeamTime > 0.6f)
                {
                    reflector.lastBeamTime = Time.time;
                    Color beam = pending.frequency == SoundFrequency.Low ? lowColor : pending.frequency == SoundFrequency.High ? highColor : beamColor;
                    SoundBeam.Fire(reflector, reflector.previewIncoming, beamMaterial, beam, true, pending.frequency);
                }
                continue;
            }

            ISoundReceiver receiver = target.GetComponent<ISoundReceiver>();
            if (receiver != null)
            {
                SoundHit soundHit = new SoundHit();
                soundHit.strong = true;
                soundHit.viaReflector = false;
                soundHit.reflections = 0;
                soundHit.frequency = pending.frequency;
                soundHit.point = pending.point;
                receiver.OnSoundHit(soundHit);
            }
        }
    }

    private void UpdateFrequencyText()
    {
        if (frequencyText == null)
        {
            return;
        }
        frequencyText.gameObject.SetActive(allowFrequency);
        switch (frequency)
        {
            case SoundFrequency.Low:
                frequencyText.text = "[1 발 구르기]   2 손뼉   3 손가락 튕기기";
                frequencyText.color = lowColor;
                break;
            case SoundFrequency.High:
                frequencyText.text = "1 발 구르기   2 손뼉   [3 손가락 튕기기]";
                frequencyText.color = highColor;
                break;
            default:
                frequencyText.text = "1 발 구르기   [2 손뼉]   3 손가락 튕기기";
                frequencyText.color = midColor;
                break;
        }

        if (frequencyFrame != null)
        {
            Color frame = frequency == SoundFrequency.Low ? lowColor : frequency == SoundFrequency.High ? highColor : midColor;
            frame.a = 0.35f;
            foreach (Image edge in frequencyFrame)
            {
                edge.color = frame;
            }
        }
    }

    // 걸을 때 PlayerController 가 호출: 작은 발소리 (쿨타임 없음)
    public void EmitFootstep(Vector2 origin)
    {
        Emit(origin, footstepRays, footstepLifetime, false, footstepSpeed, footstepBounces);
        PlayVoice(footstepClip, footstepVolume, 1f);
    }

    // origin 에서 count 개의 음파를 원형으로 내보낸다 (반전 연결 물체가 소리를 낼 때도 사용)
    // waveSpeed, bounces 를 생략하면(-1) 기본값(speed, maxBounces)을 쓴다
    public void Emit(Vector2 origin, int count, float life, bool strong = false, float waveSpeed = -1f, int bounces = -1,
        SoundFrequency waveFrequency = SoundFrequency.Mid)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            Wave wave = new Wave();
            wave.origin = origin;
            wave.position = origin;
            wave.direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            wave.life = life;
            wave.bounces = bounces >= 0 ? bounces : maxBounces;
            wave.speed = waveSpeed > 0f ? waveSpeed : speed;
            wave.strong = strong;
            wave.frequency = waveFrequency;
            waves.Add(wave);
        }
    }

    private void Update()
    {
        UpdateHeat();
        UpdatePendingHits();
        UpdatePendingFreeze();

        // 뒤에서부터 돌아야 중간에 지워도 순서가 꼬이지 않는다
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            Wave wave = waves[i];
            Move(ref wave, wave.speed * Time.deltaTime);
            wave.life -= Time.deltaTime;

            if (wave.life <= 0f || wave.bounces < 0)
            {
                waves.RemoveAt(i);
            }
            else
            {
                waves[i] = wave;
            }
        }
    }

    // 음파 하나를 step 만큼 이동시킨다. 앞에 단단한 물체가 있으면 반사
    private void Move(ref Wave wave, float step)
    {
        RaycastHit2D hit;
        if (FindSolidHit(wave.position, wave.direction, step, wave.frequency, out hit))
        {
            // 센서 같은 "소리를 듣는 물체"에게 맞았다고 알린다 (인터페이스로 종류와 상관없이)
            ISoundReceiver receiver = hit.collider.GetComponent<ISoundReceiver>();
            if (receiver != null)
            {
                SoundHit soundHit = new SoundHit();
                soundHit.strong = wave.strong;
                soundHit.viaReflector = wave.reflections > 0;
                soundHit.reflections = wave.reflections;
                soundHit.frequency = wave.frequency;
                soundHit.point = hit.point;
                receiver.OnSoundHit(soundHit);
            }

            // 물체마다 다른 반향음 (금속 탱 / 나무 톡 / 유리 팅). 처음 퍼진 손뼉 소리만
            if (wave.strong && !wave.bounced)
            {
                SurfaceSound surface = hit.collider.GetComponent<SurfaceSound>();
                if (surface != null)
                {
                    float pitch = wave.frequency == SoundFrequency.Low ? 0.8f : wave.frequency == SoundFrequency.High ? 1.25f : 1f;
                    surface.Ring(hit.point, clapId, pitch);
                }
            }

            // 손뼉 소리가 반사판에 처음 닿으면: 꺾인 소리의 길을 빛줄기로 보여 주고, 그 길 끝의 센서에 알린다
            SoundReflector reflector = hit.collider.GetComponent<SoundReflector>();
            if (reflector != null && reflector.feeder == null && !reflector.IsDone && wave.strong && !wave.bounced && Time.time - reflector.lastBeamTime > 0.6f)
            {
                reflector.lastBeamTime = Time.time;
                Color frequencyBeam = wave.frequency == SoundFrequency.Low ? lowColor : wave.frequency == SoundFrequency.High ? highColor : beamColor;
                // 들어온 방향은 반사판마다 정해 둔 방향(previewIncoming)으로 본다: 어디서 손뼉을 쳤든
                // E 로 돌렸을 때 본 미리보기 경로와 똑같이 나간다 (서 있는 위치마다 줄기가 달라진다는 피드백)
                SoundBeam.Fire(reflector, reflector.previewIncoming, beamMaterial, frequencyBeam, true, wave.frequency);
            }

            // 바로 직전에 반사판에서 꺾인 소리인지 표시한다
            // (다른 벽에 한 번 더 튕기면 지워진다 → 반사판에서 센서로 곧장 간 소리만 인정)
            wave.reflections = reflector != null ? wave.reflections + 1 : 0;

            // 부딪힌 벽(또는 문)의 그 부분이 빛나며 형태가 드러난다
            EchoRevealable revealable = hit.collider.GetComponent<EchoRevealable>();
            if (revealable != null)
            {
                revealable.Reveal(hit.point, ColorOfSolid(hit.collider), wallRevealRadius, wallDotLife, wave.bounced ? reflectedBrightness : 1f);
            }

            wave.position = hit.point + hit.normal * 0.02f;               // 벽 안으로 파고들지 않게 살짝 띄운다
            wave.direction = Vector2.Reflect(wave.direction, hit.normal); // 입사각 = 반사각
            wave.bounces--;
            wave.bounced = true;
        }
        else
        {
            wave.position += wave.direction * step;
        }

        // 지나간 자리: 바닥과 그 위의 장치(출구, 구덩이, 스위치, 다리)가 드러난다
        wave.travelled += step;
        if (wave.travelled >= dotSpacing)
        {
            wave.travelled = 0f;
            RevealFloor(wave);
        }
    }

    // 소리가 지나가는 자리의 바닥 조각과, 그 자리에 있는 장치들을 드러낸다
    private void RevealFloor(Wave wave)
    {
        // 파도 표현: 바닥은 처음 퍼져 나가는 소리의 앞부분만 그린다
        // (튕겨 돌아온 소리까지 바닥을 그리면 방 전체가 계속 다시 켜져서, 다 보였다가 한꺼번에 사라지는 것처럼 보인다)
        if (wave.bounced)
        {
            return;
        }

        float life = wallDotLife * 0.8f;
        if (floor != null)
        {
            floor.Reveal(wave.position, floorColor, floorRevealRadius, life);
        }
        if (ceiling != null)
        {
            ceiling.Reveal(wave.position, wallColor, floorRevealRadius, life); // 천장은 벽과 같은 색
        }

        // 바닥에 놓인 것들 (출구, 구덩이, 스위치, 발판, 다리). 색은 ColorOfFloor 와 같은 규칙
        Physics2D.OverlapPoint(wave.position, pointFilter, pointHits);
        Color color = ColorOfFloorHits();
        for (int h = 0; h < pointHits.Count; h++)
        {
            Collider2D hit = pointHits[h];
            EchoRevealable revealable = hit.GetComponent<EchoRevealable>();
            if (revealable == null || revealable == floor)
            {
                continue;
            }

            // 데이터 조각(진짜·가짜)과 소리 다리는 놓인 바닥 색(예: 구덩이의 빨강)이 아니라 자기 색(하늘색)으로 빛난다
            Color own = color;
            if (hit.GetComponent<DataFragment>() != null || hit.GetComponent<CorruptCore>() != null || hit.GetComponent<SensorBridge>() != null
                || hit.GetComponent<HiddenMemo>() != null)
            {
                own = hit.GetComponent<Tint>().Color;
                own.a = 1f;
                // 내 파동이 데이터에 닿았다 → 그 데이터의 신호 상태를 HUD 로 (종합 맵)
                if (wave.strong && DataSignalReader.Instance != null && (hit.GetComponent<DataFragment>() != null || hit.GetComponent<CorruptCore>() != null))
                {
                    DataSignalReader.Instance.Touched(hit.transform);
                }
            }
            revealable.Reveal(wave.position, own, floorRevealRadius, life);
        }

    }

    // 우클릭: 지금 퍼지고 있는 손뼉 소리를 그 자리에서 굳힌다
    // 손뼉(strong) 줄기마다 발판 한 장을 만들고, 그 줄기는 멈춘다 (발소리는 굳지 않는다)
    // 우클릭 굳히기 (플레이어가 부른다)
    //  예전에는 누른 그 순간에 굳힐 물결이 없으면(아직 구덩이 위에 안 닿았거나, 이미 사라졌으면) 아무 일도 없어서
    //  "3~4번 눌러야 굳는다"는 버그처럼 느껴졌다 → 0.7초 동안 입력을 기억해 두고, 물결이 굳힐 수 있는 곳에 닿는 순간 굳힌다
    private float pendingFreezeUntil = -1f;
    private float nextFreezeTipTime;

    public bool TryFreeze()
    {
        if (!allowFreeze) return false;
        if (TryFreezeNow(true)) { pendingFreezeUntil = -1f; return true; }
        bool anyStrong = false;
        for (int i = 0; i < waves.Count; i++) if (waves[i].strong) { anyStrong = true; break; }
        if (anyStrong && !(freezeCharges >= 0 && freezeLeft <= 0))
        {
            pendingFreezeUntil = Time.time + 0.7f; // 곧 닿을 물결을 기다린다
        }
        else if (!anyStrong && Time.time >= nextFreezeTipTime && GameManager.instance != null && !(freezeCharges >= 0 && freezeLeft <= 0))
        {
            nextFreezeTipTime = Time.time + 2f;
            GameManager.instance.ShowNotice("굳힐 소리가 없다 · 손뼉을 치고, 물결이 퍼지는 동안 우클릭", frozenColor);
        }
        return false;
    }

    private void UpdatePendingFreeze()
    {
        if (pendingFreezeUntil < 0f) return;
        if (TryFreezeNow(true)) { pendingFreezeUntil = -1f; return; }
        if (Time.time >= pendingFreezeUntil)
        {
            pendingFreezeUntil = -1f;
            TryFreezeNow(false); // 끝내 못 굳혔으면 이유를 알려 준다 ("여기서는 소리가 굳지 않는다")
        }
    }

    private bool TryFreezeNow(bool silentOutside)
    {
        if (!allowFreeze)
        {
            return false; // 이 스테이지에서는 굳히기가 없다 (스테이지 2 전용)
        }
        if (freezeCharges >= 0 && freezeLeft <= 0)
        {
            if (GameManager.instance != null) GameManager.instance.ShowNotice("더 이상 소리를 굳힐 수 없다 (떨어지면 다시 채워진다)");
            return false;
        }

        int made = 0;
        int outside = 0;
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            if (!waves[i].strong)
            {
                continue;
            }
            if (!InFreezeArea(waves[i].position))
            {
                outside++;
                continue;
            }

            CreatePlatform(waves[i].position);
            waves.RemoveAt(i);
            made++;
        }

        if (made == 0 && outside > 0 && !silentOutside && GameManager.instance != null)
        {
            GameManager.instance.ShowNotice("여기서는 소리가 굳지 않는다");
        }
        if (made > 0 && GlitchOverlay.instance != null)
        {
            GlitchOverlay.instance.Burst(0.12f, 0.4f);
        }
        if (made > 0)
        {
            Sfx.Play(freezeClip);
        }
        if (made > 0 && freezeCharges >= 0)
        {
            freezeLeft--;
            if (GameManager.instance != null) GameManager.instance.ShowNotice("굳히기 남음 " + freezeLeft + " / " + freezeCharges, frozenColor);
        }
        return made > 0;
    }

    private bool InFreezeArea(Vector2 position)
    {
        if (freezeAreas == null || freezeAreas.Length == 0) return true;
        foreach (Rect area in freezeAreas)
        {
            if (area.Contains(position)) return true;
        }
        return false;
    }

    // 굳은 소리 발판 한 장
    // 루트: 위치와 크기, 발밑 판정용 2D 트리거, SoundPlatform
    // 자식 "Visual": 보이는 얇은 상자 (Unity 기본 상자. 3D 충돌체는 지운다)
    // ※ 3D 충돌체와 2D 충돌체는 한 오브젝트에 같이 있을 수 없어서 루트와 자식으로 나눴다
    //   (Destroy 는 프레임 끝에 지워지므로, 같은 오브젝트에 바로 2D 충돌체를 붙이면 충돌한다)
    private void CreatePlatform(Vector2 position)
    {
        GameObject platform = new GameObject("Sound Platform");
        platform.transform.SetParent(transform.parent, false);
        platform.transform.position = new Vector3(position.x, position.y, 0f);
        platform.transform.localScale = new Vector3(freezeTileSize, freezeTileSize, 1f);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        Destroy(visual.GetComponent<Collider>());
        visual.transform.SetParent(platform.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0f, -0.03f);
        visual.transform.localScale = new Vector3(1f, 1f, 0.05f);
        visual.GetComponent<Renderer>().sharedMaterial = frozenMaterial;

        BoxCollider2D trigger = platform.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;

        SoundPlatform sound = platform.AddComponent<SoundPlatform>();
        sound.duration = freezeDuration;
        sound.color = frozenColor;
    }

    // 가장 가까운 단단한 물체를 찾는다 (플레이어 자신, 시작점이 안에 있는 콜라이더는 제외)
    // 저음은 얇은 벽(SoundPermeable)을 통과한다
    private bool FindSolidHit(Vector2 origin, Vector2 direction, float distance, SoundFrequency waveFrequency, out RaycastHit2D best)
    {
        best = new RaycastHit2D();
        bool found = false;
        int count = Physics2D.Raycast(origin, direction, solidFilter, hitBuffer, distance);

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = hitBuffer[i];
            if (hit.distance < 0.001f || hit.collider.GetComponent<PlayerController>() != null)
            {
                continue;
            }
            if (waveFrequency == SoundFrequency.Low && hit.collider.GetComponent<SoundPermeable>() != null)
            {
                continue;
            }

            if (!found || hit.distance < best.distance)
            {
                best = hit;
                found = true;
            }
        }
        return found;
    }

    // 부딪힌 물체의 색: 문 등 색이 있는 장치는 그 색, 나머지는 벽 색
    private Color ColorOfSolid(Collider2D solid)
    {
        // 노란 문, 센서(주파수 색), 유리는 자기 색으로 보인다 → 무엇인지 색으로 알아볼 수 있다
        bool isDevice = solid.GetComponent<SafeGate>() != null || solid.GetComponent<SoundSensor>() != null || solid.GetComponent<GlassPanel>() != null;

        if (isDevice)
        {
            Color color = solid.GetComponent<Tint>().Color;
            color.a = 1f;
            return color;
        }
        return wallColor;
    }

    // 바닥에 있는 것의 색: 출구 > 구덩이 > 빈 바닥
    private Color ColorOfFloorHits()
    {
        bool onPit = false;
        for (int h = 0; h < pointHits.Count; h++)
        {
            Collider2D hit = pointHits[h];
            if (hit.GetComponent<ExitZone>() != null)
            {
                return exitColor;
            }
            if (hit.GetComponent<Pit>() != null)
            {
                onPit = true;
            }
        }
        return onPit ? pitColor : waveColor;
    }


}
