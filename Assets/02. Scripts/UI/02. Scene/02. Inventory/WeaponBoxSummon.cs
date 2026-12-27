using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine;

internal interface IWeaponBoxSummon
{
    void Play(WeaponBoxResult result, Action completed);
    void Stop();
}

internal static class WeaponBoxPresentation
{
    internal const float Duration = 2f;
    internal const float BeamStart = 0.80f;
    internal const float DropStart = 1.20f;
    internal const float Impact = 1.35f;

    internal static bool IsSpecial(ERarity rarity) => rarity >= ERarity.유니크;

    internal static Weapon Representative(WeaponBoxResult result)
    {
        foreach (var card in result.Cards)
            if (card.Rarity == result.HighestRarity) return card.Weapon;
        return null;
    }

    internal static Color BeamColor(ERarity rarity)
    {
        if (rarity == ERarity.커먼) return WeaponCodexLayout.RarityColors[(int)rarity];
        ColorUtility.TryParseHtmlString(SceneHandler.GetRarityColor(rarity), out var color);
        return rarity == ERarity.마스터 ? Color.Lerp(color, Color.white, 0.82f) : color;
    }

    internal static float Range(float time, float from, float to) => Mathf.Clamp01((time - from) / (to - from));
    internal static float Smooth(float time, float from, float to) => Mathf.SmoothStep(0, 1, Range(time, from, to));
}

internal sealed class WeaponBoxSummon : IWeaponBoxSummon
{
    private readonly MonoBehaviour host;
    private readonly GameManager game;
    private readonly WeaponBoxStage scene;
    private readonly AudioSource audio;
    private Coroutine playing;

    internal WeaponBoxSummon(MonoBehaviour host, GameManager game, WeaponBoxStage scene, AudioSource audio)
    {
        this.host = host;
        this.game = game;
        this.scene = scene;
        this.audio = audio;
    }

    public void Play(WeaponBoxResult result, Action completed)
    {
        Stop();
        var representative = WeaponBoxPresentation.Representative(result);
        scene?.Begin(result.HighestRarity, representative);
        if (scene != null && representative != null)
            game.aAResourceManager.SetExactSpriteAsync(representative, scene.Silhouette,
                new Color32(17, 20, 33, 255)).Forget();
        if (scene != null && representative == null)
        {
            foreach (var card in result.Cards)
                if (card.Rarity == result.HighestRarity)
                {
                    scene.Silhouette.sprite = GuildShop.Art(card.Part);
                    scene.Silhouette.color = new Color32(17,20,33,255);
                    break;
                }
        }
        if (audio != null && game.soundManager != null)
            game.soundManager.PlayExclusiveSFX("WeaponSummon", audio);
        playing = host.StartCoroutine(Run(completed));
    }

    private IEnumerator Run(Action completed)
    {
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < WeaponBoxPresentation.Duration)
        {
            Exception failure = null;
            try { scene?.Render(Time.unscaledTime - start); }
            catch (Exception error) { failure = error; }
            if (failure != null)
            {
                Debug.LogException(failure);
                break;
            }
            yield return null;
        }

        playing = null;
        completed();
    }

    public void Stop()
    {
        if (playing != null)
        {
            host.StopCoroutine(playing);
            playing = null;
        }
        if (audio != null)
        {
            audio.Stop();
            audio.clip = null;
        }
        if (scene != null)
        {
            game.aAResourceManager.CancelSpriteLoad(scene.Silhouette);
            scene.ResetToBackdrop();
        }
    }
}
