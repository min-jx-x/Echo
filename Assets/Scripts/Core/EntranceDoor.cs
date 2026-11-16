using UnityEngine;

// 방에 들어온 뒤 등 뒤의 입구 문이 닫히는 연출
// 씬이 시작될 때는 열려 있다가(앞 방에서 이어서 들어온 것처럼) 잠시 뒤 솟아올라 닫힌다
// 충돌은 처음부터 막혀 있어서 되돌아갈 수는 없다
public class EntranceDoor : MonoBehaviour
{
    public float closeDelay = 0.7f;

    private HeightAnimator doorHeight;

    private void Awake()
    {
        doorHeight = GetComponent<HeightAnimator>();
    }

    private void Start()
    {
        doorHeight.SetRaised(false, true);
        Invoke(nameof(Close), closeDelay);
    }

    private void Close()
    {
        doorHeight.SetRaised(true, false);
    }
}
