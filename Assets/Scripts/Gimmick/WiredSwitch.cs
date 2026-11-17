using UnityEngine;

// 벽 스위치: E 로 누른다. 전선이 문까지 이어진 스위치만 문을 연다
// 어느 스위치가 맞는지는 저음 손뼉으로 전선을 따라가 봐야 알 수 있다
public class WiredSwitch : MonoBehaviour, IInteractable
{
    public SafeGate[] gates;   // 전선이 이어진 문 (가짜 스위치는 비어 있다)
    public EchoSystem echo;
    public Color pressedColor = new Color(0.4f, 1f, 0.55f);

    private bool used;

    public void Interact(PlayerController player)
    {
        if (gates == null || gates.Length == 0)
        {
            // 가짜 스위치: 합선! 에코 렌더러가 과부하된다 (3초간 완전한 어둠)
            if (echo != null) echo.ForceOverload();
            if (GameManager.instance != null) GameManager.instance.ShowNotice("[SHORT CIRCUIT] 잘못된 회로: 렌더러 과부하");
            if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.6f, 1f);
            return;
        }

        if (used)
        {
            return;
        }
        used = true;

        Tint tint = GetComponent<Tint>();
        if (tint != null) tint.Color = pressedColor;

        foreach (SafeGate gate in gates)
        {
            gate.Open();
            if (echo != null) echo.Emit(gate.transform.position, 24, 0.8f);
        }
        if (GameManager.instance != null) GameManager.instance.ShowNotice("전원 연결: 문이 열렸다", pressedColor);
    }
}
