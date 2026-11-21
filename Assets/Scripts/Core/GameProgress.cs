// 스테이지를 넘어가도 남는 기록 (static 이라 씬이 바뀌어도 유지된다)
//  - 숨은 개발자 메모를 몇 개 찾았는지 (엔딩에서 보여 준다)
//  - 타이틀에서 새로 시작하면 지운다
public static class GameProgress
{
    public const int MemoCount = 6;
    public static bool[] memoFound = new bool[MemoCount];

    public static int MemosFound
    {
        get
        {
            int count = 0;
            foreach (bool found in memoFound) if (found) count++;
            return count;
        }
    }

    public static void Reset()
    {
        memoFound = new bool[MemoCount];
    }
}
