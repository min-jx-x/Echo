using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 마지막 스테이지 클리어 연출: 인트로에서 "모니터 속으로 빨려 들어간 것"의 반대
//  1) 플레이어 자리에서 하얀 파동이 방 전체로 퍼지며, 지나온 방의 윤곽이 전부 켜진다 (렌더러 재구성)
//  2) 시점이 몸을 떠나 천장 위로 빠져나가며, 밝게 빛나는 방 전체를 내려다본다
//  3) 화면이 하얗게 번지며 → 엔딩(실습실, 모니터 밖으로 빠져나오는 장면)으로 이어진다
public class FinalClear : MonoBehaviour
{
    public EchoSystem echo;
    public Camera cam;
    public Vector3 roomCenter;
    public GameObject ceiling;           // 위에서 내려다볼 때 가리지 않게 끈다
    public Image whiteout;               // 마지막에 화면을 덮는 흰 판
    public Text subtitle;
    public AudioClip successClip;
    public string nextScene;
    public GameObject[] pastRooms = new GameObject[0]; // 지금까지의 방 (스테이지 0 부터, 처음엔 꺼져 있다)
    public Vector3[] roomCenters = new Vector3[0];
    public Vector3 overviewCenter;       // 모든 방의 가운데
    public float overviewPitch = 50f;    // 내려다보는 각도 (수평에서 아래로)
    public Vector2 overviewMin;          // 모든 방을 감싸는 영역 (바닥 평면)
    public Vector2 overviewMax;
    public float lineScale = 3.5f;       // 조망할 때 윤곽선 굵기 배율

    private bool playing;

    public void Play()
    {
        if (playing)
        {
            return;
        }
        playing = true;
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        Vector2 origin = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
        Color white = new Color(0.85f, 0.95f, 1f);

        // 1) 렌더러 재구성: 하얀 고리가 플레이어에게서 방 끝까지 퍼진다
        Say("마지막 데이터 조각이 맞춰진다.");
        Sfx.Play(successClip);
        FirstPersonCamera.Shake(0.8f, 0.6f);
        if (GlitchOverlay.instance != null) GlitchOverlay.instance.Burst(0.3f, 0.6f);
        if (echo != null) echo.RewardPulse(origin);
        for (float r = 0.5f; r <= 14f; r += 0.7f)
        {
            if (echo != null) echo.Flash(origin, r, white, 8f, 1f);
            yield return new WaitForSeconds(0.05f);
        }
        yield return new WaitForSeconds(0.4f);

        // 2) 몸을 떠나 뒤로, 위로 빠져나간다 → 지금까지 지나온 방들이 50도 각도로 한눈에 보인다
        Say("[SYSTEM] Rebuilding renderer...");
        FirstPersonCamera fps = cam.GetComponent<FirstPersonCamera>();
        if (fps != null) fps.enabled = false;
        if (ceiling != null) ceiling.SetActive(false);
        cam.transform.SetParent(null, true);
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 200f);
        foreach (GameObject room in pastRooms)
        {
            if (room != null) room.SetActive(true); // 아직 어둡다 (윤곽은 소리/빛이 닿아야 보인다)
        }

        // 북쪽을 바라보며 수평에서 overviewPitch 도 아래를 본다 (-Z 가 위, +Z 가 아래)
        float pitch = overviewPitch * Mathf.Deg2Rad;
        Vector3 forward = new Vector3(0f, Mathf.Cos(pitch), Mathf.Sin(pitch));
        Quaternion endRotation = Quaternion.LookRotation(forward, Vector3.back);
        Vector3 startPosition = cam.transform.position;
        Quaternion startRotation = cam.transform.rotation;
        float startFov = cam.fieldOfView;
        Vector3 endPosition = FitOverview(forward, endRotation, 50f); // 모든 방이 화면에 꼭 맞게 들어오는 거리
        cam.transform.position = startPosition;
        cam.transform.rotation = startRotation;
        cam.fieldOfView = startFov;
        foreach (EchoRevealable revealable in FindObjectsByType<EchoRevealable>(FindObjectsSortMode.None))
        {
            revealable.SetWidthScale(lineScale);
        }
        float rise = 3.4f;
        for (float t = 0f; t < rise; t += Time.deltaTime)
        {
            float k = t / rise;
            float ease = k < 0.5f ? 4f * k * k * k : 1f - Mathf.Pow(-2f * k + 2f, 3f) / 2f; // 천천히 → 빠르게 → 천천히
            cam.transform.position = Vector3.Lerp(startPosition, endPosition, ease);
            cam.transform.rotation = Quaternion.Slerp(startRotation, endRotation, Mathf.SmoothStep(0f, 1f, k));
            cam.fieldOfView = Mathf.Lerp(startFov, 50f, ease);
            if (Mathf.Repeat(t, 0.5f) < Time.deltaTime && echo != null)
            {
                echo.Flash(roomCenter, 9f, white, 10f, 1f); // 마지막 방은 계속 빛난다
            }
            yield return null;
        }

        // 지나온 방이 처음 방부터 차례로 켜진다 (스테이지 0 → 1 → ... → 지금)
        Say("지금까지 지나온 길.");
        for (int i = 0; i < roomCenters.Length; i++)
        {
            if (echo != null) echo.Flash(roomCenters[i], 9f, white, 10f, 1f);
            Sfx.Play(successClip, 0.25f);
            yield return new WaitForSeconds(0.45f);
        }
        if (echo != null) echo.Flash(overviewCenter, 60f, Color.white, 10f, 1f);
        yield return new WaitForSeconds(0.8f);
        Say("눈이 부시다.");
        yield return new WaitForSeconds(1.6f);

        // 3) 하얗게 번진다 → 엔딩
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            if (whiteout != null) whiteout.color = new Color(1f, 1f, 1f, t / 1.2f);
            cam.transform.position -= cam.transform.forward * Time.deltaTime * 6f; // 더 뒤로
            yield return null;
        }
        if (whiteout != null) whiteout.color = Color.white;
        yield return new WaitForSeconds(0.3f);
        SceneManager.LoadScene(nextScene);
    }

    // 카메라를 그 각도로 두고, 모든 방의 모서리(바닥과 벽 위)가 화면 안(여백 4%)에 들어오는 가장 가까운 거리를 찾는다
    private Vector3 FitOverview(Vector3 forward, Quaternion rotation, float fov)
    {
        cam.transform.rotation = rotation;
        cam.fieldOfView = fov;
        Vector3[] corners = new Vector3[8];
        int n = 0;
        foreach (float z in new[] { 0f, -2.2f })
        {
            corners[n++] = new Vector3(overviewMin.x, overviewMin.y, z);
            corners[n++] = new Vector3(overviewMax.x, overviewMin.y, z);
            corners[n++] = new Vector3(overviewMin.x, overviewMax.y, z);
            corners[n++] = new Vector3(overviewMax.x, overviewMax.y, z);
        }
        Vector3 center = new Vector3((overviewMin.x + overviewMax.x) * 0.5f, (overviewMin.y + overviewMax.y) * 0.5f, -1.1f);
        for (float distance = 8f; distance < 150f; distance += 0.5f)
        {
            cam.transform.position = center - forward * distance;
            bool fits = true;
            foreach (Vector3 corner in corners)
            {
                Vector3 v = cam.WorldToViewportPoint(corner);
                if (v.z <= 0f || v.x < 0.04f || v.x > 0.96f || v.y < 0.04f || v.y > 0.96f)
                {
                    fits = false;
                    break;
                }
            }
            if (fits) return cam.transform.position;
        }
        return center - forward * 40f;
    }

    private void Say(string line)
    {
        if (subtitle != null) subtitle.text = line;
    }
}
