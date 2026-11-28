using UnityEngine;

// 데이터 조각: 흩어진 "내 프로젝트 데이터" (이름, 학번)
// 어둠 속에서는 소리가 닿아야 보인다. 위로 지나가면 회수된다
// 스테이지의 데이터를 모두 모아야 출구로 나갈 수 있다 (GameManager 가 판정)
public class DataFragment : MonoBehaviour
{
    public string label = "이름: 강민재"; // 회수했을 때 보여 줄 내용

    private bool collected;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || other.GetComponent<PlayerController>() == null)
        {
            return;
        }

        collected = true;
        if (GameManager.instance != null)
        {
            GameManager.instance.CollectFragment(label);
        }
        gameObject.SetActive(false);
    }
}
