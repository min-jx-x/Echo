using System.IO;
using UnityEngine;

// 플레이테스트 기록: 스테이지마다 클리어 시간, 손뼉 수, 추락 수, GC 삭제 수, 힌트(Tab) 연 횟수, 다시 시작 수를 센다
// 클리어하면 ECHO.exe 옆 playtest_log.csv 에 한 줄씩 덧붙인다 (에디터에서는 프로젝트 폴더)
// 같은 스테이지를 다시 시작해도(GC 삭제, 메뉴의 다시 시작) 기록은 이어서 센다 → "그 스테이지에 실제로 걸린 시간"
public static class PlaytestLog
{
    public static string session = "";
    private static string stage = "";
    private static float stageStart;
    private static int claps, falls, deaths, hints, restarts;
    public static int totalClaps;
    public static float totalTime;

    private static string FilePath
    {
        get { return Path.Combine(Path.GetDirectoryName(Application.dataPath), "playtest_log.csv"); }
    }

    public static void NewGame()
    {
        session = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        totalClaps = 0;
        totalTime = 0f;
        stage = "";
    }

    // 스테이지 씬이 시작될 때 (다시 시작으로 같은 스테이지가 또 열리면 이어서 센다)
    public static void BeginStage(string sceneName)
    {
        if (session == "") NewGame(); // 타이틀을 거치지 않고 바로 스테이지에서 시작한 경우 (에디터)
        if (sceneName == stage) return;
        stage = sceneName;
        stageStart = Time.realtimeSinceStartup;
        claps = falls = deaths = hints = restarts = 0;
    }

    public static void Clap() { claps++; totalClaps++; }
    public static void Fall() { falls++; }
    public static void Death() { deaths++; }
    public static void Hint() { hints++; }
    public static void Restart() { restarts++; }

    // 스테이지 클리어: 한 줄 기록
    public static void EndStage()
    {
        if (stage == "") return;
        float seconds = Time.realtimeSinceStartup - stageStart;
        totalTime += seconds;
        try
        {
            bool newFile = !File.Exists(FilePath);
            using (StreamWriter writer = new StreamWriter(FilePath, true, System.Text.Encoding.UTF8))
            {
                if (newFile) writer.WriteLine("session,stage,seconds,claps,falls,gc_deleted,hints,restarts,memos_total");
                writer.WriteLine(string.Join(",", session, stage, seconds.ToString("0.0"), claps, falls, deaths, hints, restarts, GameProgress.MemosFound));
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("플레이테스트 기록 저장 실패: " + e.Message); // 기록 실패가 게임을 막지 않게
        }
        stage = "";
    }
}
