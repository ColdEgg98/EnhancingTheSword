using Cysharp.Threading.Tasks;

interface IMiniGame
{
    UniTask<MiniGameResult> Play();
}

public enum MiniGameGrade {Perfect, Good, Miss}

public class MiniGameResult
{
    public bool isPlayed;
    public MiniGameGrade grade;

    public float GetBonusChance(double perfectRatio = 0) => !isPlayed ? 0f : grade switch
    {
        MiniGameGrade.Perfect => 0.15f + (float)perfectRatio,
        MiniGameGrade.Good => 0.75f,
        MiniGameGrade.Miss => -0.05f,
        _ => 0f
    };
}