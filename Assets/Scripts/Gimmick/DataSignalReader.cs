using System.Collections.Generic;
using UnityEngine;

// 데이터 신호 읽기 (종합 맵): 진짜 데이터와 손상된 가짜 데이터는 둘 다 분홍이라 어둠 속에서 구별이 어렵다
//  → 내 소리의 파동이 실제로 닿은 데이터에만 HUD 관찰 문구를 띄운다 (벽·문 뒤에 있으면 파동이 막혀 뜨지 않는다)
//  정답("가짜다")이 아니라 신호 상태만 보여 준다. EchoSystem 이 파동이 데이터를 지날 때 Touched 를 부른다
// CorruptCore 가 씬에 하나만 만든다
public class DataSignalReader : MonoBehaviour
{

    private readonly Dictionary<Transform, float> nextShow = new Dictionary<Transform, float>();

    private static readonly Color FakeColor = new Color(1f, 0.45f, 0.55f);
    private static readonly Color RealColor = new Color(1f, 0.6f, 0.9f);

    public static DataSignalReader Instance { get; private set; }

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // 파동이 데이터(진짜 또는 가짜)를 지났다
    public void Touched(Transform target)
    {
        if (target == null) return;
        CorruptCore corrupt = target.GetComponent<CorruptCore>();
        if (corrupt != null)
        {
            if (!corrupt.Triggered) Show(target, "신호가 불규칙하게 튄다", FakeColor);
            return;
        }
        if (target.name == "Data Core") Show(target, "신호가 안정적이다", RealColor);
    }

    private void Show(Transform target, string message, Color color)
    {
        float next;
        if (nextShow.TryGetValue(target, out next) && Time.time < next) return; // 한 번의 손뼉에 여러 줄기가 지나가도 한 번만
        nextShow[target] = Time.time + 0.8f;
        WorldTag.Show(target, "데이터", message, color, 2.8f, 0.8f);
    }
}
