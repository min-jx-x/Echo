using UnityEngine;

// 귀신의 "울림": 평행세계에 있는 보이지 않는 트리거
// 귀신(내 세계)과 같은 상대 위치를 따라다니며, 평행세계의 음파가 여기에 닿으면 귀신에게 알린다
// (위치는 Ghost 가 매 프레임 옮겨 준다)
public class GhostEcho : MonoBehaviour
{
    public Ghost ghost;
}
