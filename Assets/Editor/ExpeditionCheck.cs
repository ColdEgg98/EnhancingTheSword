using System;
using System.Collections;
using System.Reflection;
using Expedition;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Unity -batchmode -projectPath ... -executeMethod ExpeditionCheck.Run (without -quit).
public static class ExpeditionCheck
{
    private const string Key = "ExpeditionCheck.Running";
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a batch editor.");
        EditorSceneManager.OpenScene("Assets/01. Scenes/Expedition Test Scene.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (!Application.isBatchMode || !SessionState.GetBool(Key, false)) return;
        SessionState.EraseBool(Key);
        Time.captureFramerate = 60;
        var battle = UnityEngine.Object.FindFirstObjectByType<ExpeditionBattle>();
        battle.StartCoroutine(Guard(Check(battle)));
    }

    private static IEnumerator Guard(IEnumerator check)
    {
        while (true)
        {
            try { if (!check.MoveNext()) break; }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); yield break; }
            yield return check.Current;
        }
        EditorApplication.Exit(0);
    }

    private static ExpeditionRun Clone(ExpeditionRun run) =>
        JsonConvert.DeserializeObject<ExpeditionRun>(JsonConvert.SerializeObject(run));

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static IEnumerator Check(ExpeditionBattle battle)
    {
        yield return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var field = typeof(ExpeditionBattle).GetField("run", flags);
        var camera = (Camera)typeof(ExpeditionBattle).GetField("battleCamera", flags).GetValue(battle);
        var rear = (SpriteRenderer)typeof(ExpeditionBattle).GetField("background", flags).GetValue(battle);
        var captain = UnityEngine.Object.FindFirstObjectByType<Captain>();
        var animator = captain.GetComponent<Animator>();
        // 60 Hz reference with range checks and critical stagger, seed 12345.
        // In Forest an interrupted enemy strike prevents 10 points of damage.
        int[] expectedFrames = { 4424, 1193, 1526 };
        int[] expectedGold = { 1480, 340, 700 };
        int[] expectedHP = { 16, 66, 30 };
        for (int level = 0; level < 3; level++)
        {
            Require(battle.SelectLevel(level), "Missing level");
            var live = (ExpeditionRun)field.GetValue(battle);
            live.seed = 12345;
            live.pending = live.storedTicks = 0;
            var offline = Clone(live);
            var longRun = Clone(live);
            var previous = Phase.Finished;
            int frames = 0, attackFrames = 0, hits = 0, crits = 0;
            double finalHP = -1;
            float size = 0;
            bool entranceZoom = false, deathZoom = false;
            live.Kill += _ => finalHP = live.hero.stats.CurrentHP;
            live.Hit += (_, damage, critical) => { hits++; if (critical) crits++; };
            while (frames < 12000 && live.clears == 0 && live.phase != Phase.Finished)
            {
                if (previous != live.phase)
                    Debug.Log($"TRACE {level} {frames} {live.phase} {captain.Status.CurrentHP} {live.pending}");
                previous = live.phase;
                if (animator.GetCurrentAnimatorStateInfo(0).IsName("Attack")) attackFrames++;
                frames++;
                yield return null;
                if (frames == 1) size = camera.orthographicSize;
                if (live.phase == Phase.Appearing) entranceZoom |= camera.orthographicSize < size * .85f;
                else if (live.phase == Phase.Dying) deathZoom |= camera.orthographicSize < size * .8f;
                else Require(Mathf.Approximately(camera.orthographicSize, size), "Zoom did not reset");
                if (frames % 137 == 0 || live.clears != 0 || live.phase == Phase.Finished)
                {
                    offline.Advance((int)(live.played - offline.played));
                    Require(live.played == frames, "Unexpected capture rate");
                    Require(live.phase == offline.phase && live.seed == offline.seed && live.pending == offline.pending &&
                        live.hero.stats.CurrentHP == offline.hero.stats.CurrentHP && live.front == offline.front &&
                        live.wave == offline.wave && live.elapsed == offline.elapsed,
                        $"Diverged at {level}/{frames} live={JsonConvert.SerializeObject(live)} offline={JsonConvert.SerializeObject(offline)}");
                    offline = Clone(offline);
                }
            }
            Debug.Log($"RESULT {level} {frames} {live.pending} hits={hits} critical={crits} attackFrames={attackFrames}");
            Require(frames < 12000 && attackFrames > 0 && hits > 0, "Missing animation or progress");
            Require(frames == expectedFrames[level] && live.pending == expectedGold[level] &&
                    finalHP == expectedHP[level], $"Scene timing or reward changed on {level}: HP={finalHP}");
            Require(live.entrance == 0 || (entranceZoom && deathZoom), "Missing boss zoom");
            Require(live.phase == Phase.Walking && live.wave == 0, "Missing loop walk");
            long firstRate = live.Hourly;
            Require(firstRate == (long)(live.earned * 216000d / live.played), "First hourly sample mismatch");
            float startX = camera.transform.position.x;
            float forestX = rear.transform.position.x - startX;
            for (int tick = 0; tick < ExpeditionRun.WalkTicks; tick++) yield return null;
            offline.Advance(ExpeditionRun.WalkTicks);
            Require(live.Hourly == firstRate, "Income fluctuated between clears");
            Require(live.phase == offline.phase && live.phase == Phase.Fighting &&
                    live.pending == offline.pending && live.wave == 0, "Loop engagement mismatch");
            Require(Mathf.Abs(camera.transform.position.x - startX - 1.6f) < .001f &&
                    System.Math.Abs(System.Math.IEEERemainder(rear.transform.position.x - camera.transform.position.x - forestX + 3.84f,
                        rear.sprite.bounds.size.x * rear.transform.localScale.x)) < .002f,
                    "Loop travel mismatch");
            Debug.Log($"LOOP PASS {level} entrance={entranceZoom} death={deathZoom}");
            var sliced = Clone(longRun);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            longRun.Advance(ExpeditionRun.Capacity);
            watch.Stop();
            Debug.Log($"BENCH {level} {watch.Elapsed.TotalMilliseconds:F3} ms {longRun.pending} G {longRun.clears} clears {longRun.phase}");
            for (int tick = 0; tick < ExpeditionRun.Capacity; tick++)
                sliced.Advance(1);
            Require(JsonConvert.SerializeObject(sliced) == JsonConvert.SerializeObject(longRun), "8 hour mismatch");
            var restored = Clone(longRun);
            restored.storedTicks = 0;
            restored.utc = DateTime.UtcNow.Ticks;
            long start = restored.utc;
            restored.Settle(start - TimeSpan.TicksPerHour);
            Require(restored.utc == start && restored.storedTicks == 0, "Clock rollback");
            restored.Settle(start + TimeSpan.TicksPerDay);
            long gold = restored.pending;
            restored.Settle(start + TimeSpan.TicksPerDay);
            Require(restored.pending == gold && restored.Full, "Duplicate offline credit or missing cap");
            longRun.Advance(600);
            Require(longRun.pending == sliced.pending, "Overflow");
            var collect = typeof(ExpeditionBattle).GetMethod("Collect", flags);
            var preview = (UserData)typeof(ExpeditionBattle).GetField("preview", flags).GetValue(battle);
            long balance = preview.previewData.goldRef + live.pending;
            collect.Invoke(battle, null);
            collect.Invoke(battle, null);
            Require(live.pending == 0 && live.storedTicks == 0 && preview.previewData.goldRef == balance, "Collection failed");

            battle.enabled = false;
            Require(live.Hit == null && live.Transition == null, "View callbacks still connected");
            var detached = Clone(live);
            live.utc = DateTime.UtcNow.Ticks - 10 * TimeSpan.TicksPerSecond;
            battle.enabled = true;
            int advanced = (int)(live.played - detached.played);
            detached.Advance(advanced);
            Require(advanced >= 600 && live.pending == detached.pending && live.seed == detached.seed &&
                captain.Status.CurrentHP == detached.hero.stats.CurrentHP, "Bad resume");
            Debug.Log($"RESUME {level} {advanced} ticks HP={captain.Status.CurrentHP} gold={live.pending}");

            foreach (int fps in new[] { 30, 120 })
            {
                Time.captureFramerate = fps;
                battle.SelectLevel(level);
                live = (ExpeditionRun)field.GetValue(battle);
                live.seed = 12345;
                live.pending = 0;
                int count = 0;
                while (live.clears == 0 && live.phase != Phase.Finished && count < fps * 100)
                {
                    count++;
                    yield return null;
                }
                double error = Math.Abs(count / (double)fps - expectedFrames[level] / 60d);
                Debug.Log($"RATE {level} {fps} fps {count} frames error={error:F6}s gold={live.pending}");
                Require(error <= 1d / fps + .00001 && live.pending == expectedGold[level], "Frame rate mismatch");
            }
            Time.captureFramerate = 60;
            yield return null;
        }
        Debug.Log("EXPEDITION PASS");
    }
}
