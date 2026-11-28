using TMPro;
using Traits;
using UnityEngine;

public sealed class TraitStatusView : MonoBehaviour
{
    private GameManager game;
    private TraitService service;
    private TextMeshProUGUI status;
    private long nextUpdate;

    public void Initialize(TextMeshProUGUI label)
    {
        game = GameManager.Instance;
        service = game.traitService;
        status = label;
        service.Changed += Invalidate;
    }

    private void OnDestroy()
    {
        if (service != null) service.Changed -= Invalidate;
    }

    private void Invalidate() => nextUpdate = 0;

    private void Update()
    {
        if (status == null) return;
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (now < nextUpdate) return;
        nextUpdate = now + 250;
        RefreshStatus(now);
    }

    private void RefreshStatus(long now)
    {
        if (game.currentData?.traitRuntime == null) return;
        var runtime = game.currentData.traitRuntime;
        var lines = new System.Collections.Generic.List<string>();
        if (now < runtime.warmUntil) lines.Add($"예열 {(runtime.warmUntil - now + 999) / 1000}초");
        else if (now < runtime.warmReadyAt) lines.Add($"예열 대기 {(runtime.warmReadyAt - now + 999) / 1000}초");
        if (runtime.flow > 0) lines.Add($"몰입 {runtime.flow}/{service.RankFor(TraitEffectKind.Flow)}");
        if (runtime.echoes > 0) lines.Add($"잔향 {runtime.echoes}/3");
        if (runtime.awakened) lines.Add("다음 강화 성공 보장");
        else if (runtime.maintains > 0 && service.RankFor(TraitEffectKind.MaintainAwakening) > 0)
            lines.Add($"연속 유지 {runtime.maintains}/{6 - service.RankFor(TraitEffectKind.MaintainAwakening)}");
        var soulState = game.currentData.soulWeapon;
        if (soulState?.protection > 0) lines.Add($"충만한 영혼 {soulState.protection}");
        status.text = string.Join("  ·  ", lines);
    }

}
