public static class EnhancementAudio
{
    public static void PlayMaintain(SoundManager soundManager)
    {
        soundManager.PlayFixedPitchSFX("EnhanceMaintain");
    }

    public static void PlayDowngrade(SoundManager soundManager)
    {
        soundManager.PlayFixedPitchSFX("EnhanceDowngrade");
    }
}
