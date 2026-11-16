using UnityEngine;

// 음향 센서: 반사판에서 꺾여 온 손뼉 소리에 맞으면 작동해서 연결된 문을 연다
// 그냥 벽에 튕긴 소리나 발소리로는 작동하지 않는다 (반사판을 제대로 맞춰야 한다)
public class SoundSensor : MonoBehaviour, ISoundReceiver
{
    public SafeGate[] gates;            // 작동하면 열 문들
    public EchoSystem echo;             // 문이 열릴 때 그 자리에서 소리를 내서 위치를 알려 준다
    public bool requireReflector = true;
    public bool requireStrong = true;
    public Color activeColor = new Color(0.4f, 1f, 0.55f);

    private bool activated;

    public void OnSoundHit(bool strong, bool viaReflector)
    {
        if (activated || (requireStrong && !strong) || (requireReflector && !viaReflector))
        {
            return;
        }

        activated = true;

        Tint tint = GetComponent<Tint>();
        if (tint != null)
        {
            tint.Color = activeColor; // 작동하면 초록색으로 (소리가 닿으면 초록 윤곽)
        }

        foreach (SafeGate gate in gates)
        {
            gate.Open();
            if (echo != null)
            {
                echo.Emit(gate.transform.position, 24, 0.8f); // 문이 열리는 소리
            }
        }

        if (GameManager.instance != null)
        {
            GameManager.instance.ShowNotice("센서 작동: 어딘가의 문이 열렸다", activeColor);
        }
        if (GlitchOverlay.instance != null)
        {
            GlitchOverlay.instance.Burst(0.2f, 0.5f);
        }
    }
}
