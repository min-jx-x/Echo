using UnityEngine;

// 음향 센서: 반사판에서 꺾여 온 손뼉 소리에 맞으면 작동해서 연결된 문을 연다
//  requiredReflections : 반사판을 몇 번 연속으로 거쳐야 하는지 (2 = 반사판 두 개를 차례로)
//  holdTime            : 문이 열려 있는 시간 (0 이면 계속 열림). 시간이 지나면 다시 닫히고 센서도 초기화
public class SoundSensor : MonoBehaviour, ISoundReceiver
{
    public SafeGate[] gates;
    public EchoSystem echo;
    public int requiredReflections = 1;
    public bool requireStrong = true;
    public float holdTime = 0f;
    public Color activeColor = new Color(0.4f, 1f, 0.55f);

    // 위치 알림: 작동 전에는 일정 간격으로 스스로 희미하게 깜빡이고 낮게 삑 울린다 (처음 보는 사람이 센서를 찾을 수 있게)
    public float beaconInterval = 2.5f;
    public AudioClip beaconClip;
    private float nextBeaconTime;
    private EchoRevealable revealable;

    private bool activated;
    private float closeTime;
    private Color idleColor;
    private Tint tint;

    private void Awake()
    {
        tint = GetComponent<Tint>();
        if (tint != null) idleColor = tint.Color;
        nextBeaconTime = Time.time + 1f;
    }

    private void Start()
    {
        revealable = GetComponent<EchoRevealable>(); // 빌더가 마지막에 붙이므로 Awake 가 아니라 Start 에서 찾는다
    }

    private void Beacon()
    {
        if (activated || Time.time < nextBeaconTime)
        {
            return;
        }
        nextBeaconTime = Time.time + beaconInterval;
        if (revealable != null)
        {
            revealable.Reveal(transform.position, idleColor, 1f, 1.2f, 0.45f); // 희미하게 (세기 45%)
        }
        if (beaconClip != null)
        {
            AudioSource.PlayClipAtPoint(beaconClip, transform.position, 0.5f);
        }
    }

    public void OnSoundHit(SoundHit hit)
    {
        if (activated || (requireStrong && !hit.strong) || hit.reflections < requiredReflections)
        {
            return;
        }

        activated = true;
        closeTime = Time.time + holdTime;
        if (tint != null) tint.Color = activeColor;

        foreach (SafeGate gate in gates)
        {
            gate.Open();
            if (echo != null) echo.Emit(gate.transform.position, 24, 0.8f); // 문이 열리는 소리
        }

        if (GameManager.instance != null)
        {
            string message = holdTime > 0f ? "센서 작동: 문이 " + holdTime.ToString("0") + "초 동안 열린다" : "센서 작동: 어딘가의 문이 열렸다";
            GameManager.instance.ShowNotice(message, activeColor);
        }
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.2f, 0.5f);
    }

    private void Update()
    {
        Beacon();
        if (!activated || holdTime <= 0f || Time.time < closeTime)
        {
            return;
        }

        // 시간이 다 됐다: 문을 다시 닫고 센서를 초기화
        activated = false;
        if (tint != null) tint.Color = idleColor;
        foreach (SafeGate gate in gates)
        {
            gate.Close();
            if (echo != null) echo.Emit(gate.transform.position, 24, 0.8f); // 문이 닫히는 소리
        }
        if (GameManager.instance != null) GameManager.instance.ShowNotice("문이 다시 닫혔다");
    }
}
