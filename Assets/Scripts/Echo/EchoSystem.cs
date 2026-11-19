using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 에코로케이션 (한 세계에 하나)
// 소리를 내면 음파 줄기들이 원형으로 퍼져 나가고, 단단한 물체(벽, 닫힌 문)에 부딪히면 반사된다
// 음파가 지나간 자리와 부딪힌 자리에 잠깐 빛나는 점을 남겨서, 완전한 어둠 속에서도 주변 모양을 알 수 있게 한다
//  - 벽: 흰색 / 문: 그 문의 색 / 출구: 초록 / 구덩이: 빨강 / 스위치·발판: 그 색
// 점은 파티클 시스템 하나로 그린다 (오브젝트를 수천 개 만들지 않아 가볍다)
public class EchoSystem : MonoBehaviour
{
    // 손뼉(Space / 클릭): 넓게, 천천히 퍼진다 → 가까운 곳부터 먼 곳까지 차례로 드러난다
    public int rayCount = 72;           // 한 번에 퍼지는 음파 줄기 수 (많을수록 먼 곳도 촘촘하게 보인다)
    public float speed = 6f;            // 음파 속력 (느릴수록 퍼져 나가는 모습이 잘 보인다)
    public float lifetime = 2f;         // 음파가 살아 있는 시간 (속력 x 시간 = 닿는 거리, 약 12칸)
    public int maxBounces = 2;          // 최대 반사 횟수
    public float cooldown = 0.8f;       // 플레이어가 연속으로 소리를 낼 수 있는 간격
    public float resonanceCooldown = 2.5f; // 내 세계에서 보내는 공명의 간격
    public float dotSpacing = 0.12f;    // 지나간 자리에 점을 찍는 간격

    // 발소리: 걸을 때 자동으로 나는 작은 소리 (바로 주변만 보인다)
    public int footstepRays = 12;
    public float footstepSpeed = 4f;        // 발소리는 느리고 짧게 퍼진다
    public float footstepLifetime = 0.35f;  // 속력 x 시간 = 약 1.4칸 (스테이지가 뒤로 갈수록 짧게)
    public int footstepBounces = 0;         // 발소리는 벽에 튕기지 않는다 (발밑만 보이게)

    // 점이 남아 있는 시간 (길수록 벽 모양을 기억하기 쉽다)
    public float wallDotLife = 1.6f;     // 소리가 닿은 형태가 남아 있는 시간
    public float floorDotLife = 0.6f;

    // 표현 방식: 소리가 닿은 벽·바닥·장치의 "형태"가 빛났다가 사라진다 (EchoRevealable)
    public EchoRevealable floor;         // 이 세계의 바닥 (조각으로 나뉘어 있다)
    public Color floorColor = new Color(0.25f, 0.32f, 0.5f);
    public float wallRevealRadius = 0.5f;  // 벽에 닿은 지점에서 이 반경 안의 벽 조각만 드러난다
    public float floorRevealRadius = 0.4f; // 소리가 지나간 바로 그 자리의 바닥 조각만 드러난다
    public bool showDots = false;          // 예전 점 표현도 같이 보일지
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
    public Color lowColor = new Color(1f, 0.6f, 0.3f);   // 저음으로 드러난 전선 색
    public Color highColor = new Color(0.85f, 1f, 1f);

    // 과부하: 손뼉을 연달아 치면 렌더러에 부하가 쌓이고, 가득 차면 잠깐 아무 소리도 낼 수 없다 (발소리 포함)
    public bool useOverload = false;     // 빌더가 스테이지 1부터 켠다
    public float heatPerClap = 0.34f;    // 손뼉 한 번에 쌓이는 부하 (3번 연속이면 가득)
    public float heatDecay = 0.15f;      // 1초에 식는 양
    public float overloadDuration = 3f;  // 과부하로 먹통이 되는 시간
    public Image heatFill;               // 화면 아래 부하 게이지 (가로 길이 = 부하)
    private float heat;
    private float overloadUntil = -999f;
    public bool IsOverloaded { get { return Time.time < overloadUntil; } }

    // 굳히기 횟수 제한 (-1 이면 무제한). 떨어지면 다시 채워진다
    public int freezeCharges = -1;
    private int freezeLeft;

    // 소리 파일 (AI 로 만든 효과음. 빌더가 Assets/Audio 에서 찾아 연결한다. 없으면 소리 없이 동작)
    public AudioClip clapClip;
    public AudioClip footstepClip;
    public AudioClip overloadClip;   // 과부하 (AI 효과음)
    public AudioClip freezeClip;     // 소리 굳히기 (AI 효과음)
    public float footstepVolume = 0.35f;
    private AudioSource voice; // 플레이어가 내는 소리 (머릿속 기준이라 2D)

    // 마지막으로 손뼉을 친 시각 (GarbageCollector 가 읽는다)
    public float LastClapTime { get { return lastPlayerEchoTime; } }

    // 손뼉을 칠 때 발밑에 퍼지는 동심원 (연출)
    public Material rippleMaterial;     // 빌더가 지정 (스스로 빛나는 반투명 재질)
    public int rippleRings = 3;

    public Color waveColor = new Color(0.70f, 0.80f, 1.00f, 0.5f);
    public Color wallColor = new Color(0.90f, 0.95f, 1.00f, 1f);
    public Color exitColor = new Color(0.40f, 1.00f, 0.55f, 1f);
    public Color pitColor = new Color(1.00f, 0.30f, 0.30f, 1f);
    public Color ghostColor = new Color(0.85f, 0.30f, 1.00f, 1f);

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
        public bool strong;     // 일부러 낸 큰 소리인지 (발소리는 false) → 귀신을 밀어낼 수 있는지
    }

    // 점이 그려지는 높이: 바닥 위 / 벽의 중간쯤
    private const float FloorDotHeight = 0.06f;
    public float wallDotMaxHeight = 2f;   // 벽에 맺히는 점의 최대 높이 (벽 높이보다 조금 낮게)

    private readonly List<Wave> waves = new List<Wave>();
    private readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[8];
    private ParticleSystem particles;
    private ContactFilter2D solidFilter;
    private float lastPlayerEchoTime = -999f;
    private float lastResonanceTime = -999f;

    private void Awake()
    {
        particles = GetComponent<ParticleSystem>();

        // 트리거(출구, 구덩이, 스위치)는 통과하고 단단한 콜라이더에만 반사되도록 한다
        solidFilter = new ContactFilter2D();
        solidFilter.useTriggers = false;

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
        SpawnRipple(origin);
        SoundFrequency current = allowFrequency ? frequency : SoundFrequency.Mid;
        PlayVoice(clapClip, 1f, current == SoundFrequency.Low ? 0.7f : current == SoundFrequency.High ? 1.5f : 1f);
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
        return true;
    }

    private void SpawnRipple(Vector2 origin)
    {
        if (rippleMaterial == null)
        {
            return;
        }
        SoundFrequency current = allowFrequency ? frequency : SoundFrequency.Mid;
        Color color = current == SoundFrequency.Low ? lowColor : current == SoundFrequency.High ? highColor : new Color(0.4f, 0.75f, 1f);
        float rippleSpeed = current == SoundFrequency.Low ? lowSpeed : current == SoundFrequency.High ? highSpeed : speed;
        EchoRipple.Spawn(origin, rippleMaterial, color, rippleSpeed, rippleRings);
    }

    // 과부하 시작 (손뼉을 너무 많이 쳤거나, 가짜 코어를 밟았을 때)
    public void ForceOverload()
    {
        heat = 1f;
        overloadUntil = Time.time + overloadDuration;
        Sfx.Play(overloadClip);
        if (GameManager.instance != null) GameManager.instance.ShowNotice("[OVERLOAD] 에코 렌더러 과부하: 잠시 아무것도 볼 수 없다");
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.6f, 1f);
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
            heatFill.transform.parent.gameObject.SetActive(true);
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
                frequencyText.text = "주파수  [ 저음 ]  중음   고음 ";
                frequencyText.color = lowColor;
                break;
            case SoundFrequency.High:
                frequencyText.text = "주파수   저음   중음  [ 고음 ]";
                frequencyText.color = highColor;
                break;
            default:
                frequencyText.text = "주파수   저음  [ 중음 ]  고음 ";
                frequencyText.color = new Color(0.7f, 0.8f, 1f);
                break;
        }
    }

    // 공명: 내 세계에서 Space 를 누르면, 평행세계의 같은 위치에서 크고 넓은 소리가 울린다
    // (내 세계는 보이지만 저쪽은 안 보이므로, 내가 저쪽의 나를 위해 주변을 비춰 주는 협동 장치)
    public bool TryEmitResonance(Vector2 origin)
    {
        if (Time.time - lastResonanceTime < resonanceCooldown)
        {
            return false;
        }

        lastResonanceTime = Time.time;
        Emit(origin, Mathf.RoundToInt(rayCount * 1.5f), lifetime * 1.3f, true);
        return true;
    }

    // 걸을 때 PlayerController 가 호출: 작은 발소리 (쿨타임 없음, 귀신을 밀어내지는 못함)
    public void EmitFootstep(Vector2 origin)
    {
        if (useOverload && IsOverloaded)
        {
            return; // 과부하 중에는 발소리 에코도 꺼진다 (완전한 어둠)
        }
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

            // 바로 직전에 반사판에서 꺾인 소리인지 표시한다
            // (다른 벽에 한 번 더 튕기면 지워진다 → 반사판에서 센서로 곧장 간 소리만 인정)
            wave.reflections = hit.collider.GetComponent<SoundReflector>() != null ? wave.reflections + 1 : 0;

            // 부딪힌 벽(또는 문)의 그 부분이 빛나며 형태가 드러난다
            EchoRevealable revealable = hit.collider.GetComponent<EchoRevealable>();
            if (revealable != null)
            {
                revealable.Reveal(hit.point, ColorOfSolid(hit.collider), wallRevealRadius, wallDotLife, wave.bounced ? reflectedBrightness : 1f);
            }
            if (showDots)
            {
                EmitDot(hit.point, ColorOfSolid(hit.collider), wave.strong ? 0.14f : 0.1f, wallDotLife, Random.Range(0.05f, wallDotMaxHeight));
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

        // 바닥에 놓인 것들 (출구, 구덩이, 스위치, 발판, 다리). 색은 ColorOfFloor 와 같은 규칙
        Color color = ColorOfFloor(wave.position, wave.origin, wave.strong);
        foreach (Collider2D hit in Physics2D.OverlapPointAll(wave.position))
        {
            EchoRevealable revealable = hit.GetComponent<EchoRevealable>();
            if (revealable == null || revealable == floor)
            {
                continue;
            }

            // 숨은 전선은 저음이 지나갈 때만 드러난다
            if (hit.GetComponent<HiddenWire>() != null)
            {
                if (wave.frequency == SoundFrequency.Low)
                {
                    revealable.Reveal(wave.position, lowColor, floorRevealRadius, wallDotLife * 1.5f);
                }
                continue;
            }

            revealable.Reveal(wave.position, color, floorRevealRadius, life);
        }

        if (showDots)
        {
            EmitDot(wave.position, color, wave.strong ? 0.1f : 0.06f, floorDotLife, FloorDotHeight);
        }
    }

    // 우클릭: 지금 퍼지고 있는 손뼉 소리를 그 자리에서 굳힌다
    // 손뼉(strong) 줄기마다 발판 한 장을 만들고, 그 줄기는 멈춘다 (발소리는 굳지 않는다)
    public bool TryFreeze()
    {
        if (freezeCharges >= 0 && freezeLeft <= 0)
        {
            if (GameManager.instance != null) GameManager.instance.ShowNotice("더 이상 소리를 굳힐 수 없다 (떨어지면 다시 채워진다)");
            return false;
        }

        int made = 0;
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            if (!waves[i].strong)
            {
                continue;
            }

            CreatePlatform(waves[i].position);
            waves.RemoveAt(i);
            made++;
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
        bool isDevice = solid.GetComponent<LinkedObject>() != null
            || solid.GetComponent<SafeGate>() != null
            || solid.GetComponent<ShadowGate>() != null;

        if (isDevice)
        {
            Color color = solid.GetComponent<Tint>().Color;
            color.a = 1f;
            return color;
        }
        return wallColor;
    }

    // 바닥에 있는 것의 색: 귀신의 울림 > 출구 > 스위치·발판 > 켜진 다리 > 구덩이 > 빈 바닥
    private Color ColorOfFloor(Vector2 point, Vector2 origin, bool strong)
    {
        Collider2D[] hits = Physics2D.OverlapPointAll(point);
        bool onPit = false;
        bool hasDevice = false;
        Color deviceColor = waveColor;

        foreach (Collider2D hit in hits)
        {
            // 귀신의 울림: 반대편 세계의 귀신에게 "들켰다"고 알리고 보라색으로 표시
            GhostEcho ghostEcho = hit.GetComponent<GhostEcho>();
            if (ghostEcho != null)
            {
                if (ghostEcho.ghost != null)
                {
                    ghostEcho.ghost.OnEchoHit(origin, strong);
                }
                return ghostColor;
            }

            if (hit.GetComponent<ExitZone>() != null)
            {
                return exitColor;
            }

            LinkedBridge bridge = hit.GetComponent<LinkedBridge>();
            bool isOnBridge = bridge != null && bridge.IsOn;
            bool isSwitch = hit.GetComponent<LinkSwitch>() != null || hit.GetComponent<PressurePlate>() != null;
            if (isSwitch || isOnBridge)
            {
                hasDevice = true;
                deviceColor = hit.GetComponent<Tint>().Color;
                deviceColor.a = 1f;
            }

            if (hit.GetComponent<Pit>() != null)
            {
                onPit = true;
            }
        }

        if (hasDevice)
        {
            return deviceColor;
        }
        return onPit ? pitColor : waveColor;
    }

    // height: 바닥에서 얼마나 떠 있는지 (카메라 쪽이 -Z 이므로 음수 방향)
    private void EmitDot(Vector2 position, Color color, float size, float life, float height)
    {
        ParticleSystem.EmitParams dot = new ParticleSystem.EmitParams();
        dot.position = new Vector3(position.x, position.y, -height);
        dot.velocity = Vector3.zero;
        dot.startColor = color;
        dot.startSize = size;
        dot.startLifetime = life;
        particles.Emit(dot, 1);
    }
}
