using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 메뉴 한 번으로 Windows 실행 파일(.exe) 만들기
// 결과: 프로젝트 폴더/Builds/ECHO/ECHO.exe (친구에게 줄 때는 ECHO 폴더 전체를 압축해서 보낸다)
public static class BuildTool
{
    private const string OutputFolder = "Builds/ECHO";
    private const string ExeName = "ECHO.exe";

    [MenuItem("ParallelEscape/Windows 빌드 (.exe)")]
    public static void BuildWindows()
    {
        // 플레이 중에 빌드하면 Unity 내부에서 "Callback unregistration failed" 오류가 난다 (Unity 쪽 알려진 문제)
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("빌드", "플레이를 멈춘 뒤에 빌드해 주세요.", "확인");
            return;
        }
        // 빌드 목록에 켜져 있는 씬만, 목록 순서대로 (첫 씬 = 타이틀)
        // 파일이 실제로 있는 씬만 (지운 씬이 목록에 남아 있으면 빌드가 실패한다). 정리된 목록을 다시 저장해 둔다
        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes.Where(scene => File.Exists(scene.path)).ToArray();
        EditorBuildSettings.scenes = existing;
        string[] scenes = existing.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("빌드", "빌드 목록에 씬이 없어요.\n먼저 ParallelEscape > 스테이지 전체 만들기 를 실행해 주세요.", "확인");
            return;
        }

        PlayerSettings.productName = "ECHO";
        PlayerSettings.companyName = "강민재 20224058";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;

        Directory.CreateDirectory(OutputFolder);
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(OutputFolder, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log("빌드 성공: " + Path.GetFullPath(OutputFolder) + "  (" + (summary.totalSize / (1024 * 1024)) + " MB, 씬 " + scenes.Length + "개)");
            EditorUtility.RevealInFinder(Path.Combine(OutputFolder, ExeName)); // 탐색기에서 폴더 열기
        }
        else
        {
            Debug.LogError("빌드 실패: 오류 " + summary.totalErrors + "개. 콘솔의 빨간 메시지를 확인하세요.");
        }
    }
}
