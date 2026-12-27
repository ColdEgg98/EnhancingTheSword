using System.Collections.Generic;
using Newtonsoft.Json;
using System.Linq;
using UnityEngine;

namespace Expedition
{
    [RequireComponent(typeof(EnemySpawner))]
    public sealed partial class ExpeditionBattle : MonoBehaviour
    {
        [SerializeField] private ExpeditionLevel[] levels;
        [SerializeField, Min(0)] private int initialLevelIndex;
        [SerializeField] private bool showLevelSelector;
        [SerializeField] private Font bossFont;
        [SerializeField] private bool godMode;
        public bool GodMode { get => godMode; set => godMode = value; }
        private readonly BrassHealthBar bossBar = new();
        private BossEnemy boss;
        private float bossFill;
        public ExpeditionLevel SelectedLevel { get; private set; }

        [SerializeField] private Captain captain;
        [SerializeField] private Transform captainHealth;
        [UnityEngine.Serialization.FormerlySerializedAs("slimeHealth")]
        [SerializeField] private Transform enemyHealth;
        [SerializeField] private SpriteRenderer background;
        [SerializeField] private Sprite trailSprite;
        [SerializeField, Min(0)] private float forestSpeed = 2.4f;
        [SerializeField] private Camera battleCamera;
        [SerializeField] private Shader impactShader;
        private SoundManager audioManager;
        private AudioSource riderAudio;
        private bool throttleStarted;
        private ImpactEffects effects;
        private Vector3 cameraRest;
        private float shake;
        private Enemy enemy;
        private EnemySpawner spawner;
        private int encounterIndex;
        private System.Action<Character, SpriteRenderer, double, bool, float> hitHandler;
        private Vector3 captainStart, enemyStart;
        private Vector3 walkFrom, walkTo;
        private Transform enemyBar;
        private readonly UserData preview = new();
        private Dictionary<string, MaterialItem> previewItems;
        private string receipt;
        private float receiptUntil;
        private GUIStyle incomeLabel;
        private string reward;
        private float rewardUntil;
        private const float Travel = 1.6f;

        private float lastAspect, restSize;
        private SpriteRenderer trail;
        private float tileWidth;
        private BrassHealthBar captainBar;
        private readonly List<BrassHealthBar> enemyBars = new();

        internal bool Integrated;
        internal bool BossVisible => boss && !Covered && phase != Phase.Walking && phase != Phase.Finished;
        internal bool Transitioning;
        private bool covered, catchingUp, hasFocus;
        private float nextCue, nextImpact;
        private AudioSource impactAudio;
        private bool firstImpact;
        private int impactFrame = -1;

        private void StopBattleAudio()
        {
            if (riderAudio) riderAudio.Stop();
            if (impactAudio) impactAudio.Stop();
        }

        private bool Audible => audioManager && !covered && !paused &&
            battleCamera && battleCamera.isActiveAndEnabled && hasFocus;

        private void Impact(string cue)
        {
            if (!Audible || cue == null || impactFrame == Time.frameCount) return;
            // Preserve the first contact even on a long frame. Never replay a backlog.
            if (!firstImpact && (catchingUp || Time.unscaledTime < nextImpact)) return;
            if (!impactAudio)
            {
                impactAudio = gameObject.AddComponent<AudioSource>();
                impactAudio.playOnAwake = false;
            }
            if (!audioManager.PlayExclusiveSFX(cue, impactAudio)) return;
            impactFrame = Time.frameCount;
            firstImpact = false;
            nextImpact = Time.unscaledTime + .075f;
        }
        internal bool Covered
        {
            get => covered;
            set { covered = value; if (value) StopBattleAudio(); }
        }

        private void Cue(string name)
        {
            if (name == null || !Audible || catchingUp || Time.unscaledTime < nextCue) return;
            if (!riderAudio)
            {
                riderAudio = gameObject.AddComponent<AudioSource>();
                riderAudio.playOnAwake = false;
            }
            if (audioManager.PlayExclusiveSFX(name, riderAudio)) nextCue = Time.unscaledTime + .075f;
        }
        private void OnApplicationFocus(bool focus)
        {
            hasFocus = focus;
            if (!focus) StopBattleAudio();
        }
        internal readonly List<CombatHit> recent = new(6);
        internal double dealt, recovered;
        internal int kills;

        void OnResolved(CombatHit hit)
        {
            if (recent.Count == 6) recent.RemoveAt(0);
            recent.Add(hit);
            if (hit.source < 0)
            {
                dealt += hit.damage;
                if (hit.killed) kills++;
            }
            if ((hit.dodged ? hit.target : hit.source) < 0) recovered += hit.recovered;
            if(hit.recovered>0 || hit.dodged){
                int who=hit.dodged?hit.target:hit.source;
                var body=who<0?captain.GetComponent<SpriteRenderer>():spawner.Active[who-run.front].GetComponent<SpriteRenderer>();
                effects.Notice(body.bounds.center,hit.recovered,hit.dodged);
            }
            if(hit.killed && hit.target>=0)effects.Cue(29);
            if(hit.dodged){effects.Cue(13);return;}
            if(hit.target<0)effects.Cue(hit.target==-1?14:15);
            if(hit.kind is AttackKind.Normal or AttackKind.Additional)
            {
                if(hit.source==-1){
                    var body=enemy.GetComponent<SpriteRenderer>();
                    effects.StrikeFx(hit.kind,body.bounds.center,hit.critical);
                    if(hit.kind==AttackKind.Additional)effects.Tint(body,new Color(1,.64f,.38f));
                }
                else if(hit.target==-1)effects.Tint(captain.GetComponent<SpriteRenderer>(),new Color(1,.35f,.34f));
                return;
            }
            if (hit.target < 0)
            {
                captain.Status.Sync(run.hero.stats);
                if (!captain.Alive) captain.GetComponent<Animator>().Play("Die",0,0);
                effects.Play(captain.GetComponent<SpriteRenderer>(),hit.damage,false,-1);
                return;
            }
            int offset = hit.target-run.front;
            var victim = spawner.Active[offset];
            victim.Status.Sync(run.Members[hit.target].stats);
            var sprite=victim.GetComponent<SpriteRenderer>();
            effects.StrikeFx(hit.kind,sprite.bounds.center,hit.critical);
            if(hit.kind is AttackKind.Thrust or AttackKind.Storm or AttackKind.Lightning)
                effects.Thunder(hit.kind,sprite.bounds.center,offset,run.swordsman.four>0);
            if (hit.kind is AttackKind.Flash or AttackKind.GreatFlash)
            {
                effects.Beam(sprite.bounds.center,hit.kind==AttackKind.GreatFlash);
                effects.Play(sprite,hit.damage,hit.critical,1,offset);
                effects.Tint(sprite,new Color(1,.87f,.37f));
            }
            else effects.Play(sprite,hit.damage,hit.critical,1,offset);
            if(hit.kind is AttackKind.Thrust or AttackKind.Storm or AttackKind.Lightning)effects.Tint(sprite,new Color(.38f,1,1));
            if(hit.kind is AttackKind.Explosion or AttackKind.Corpse or AttackKind.Masterpiece)effects.Tint(sprite,new Color(1,.54f,.19f));
            if (hit.killed && offset > 0)
            {
                victim.gameObject.SetActive(false);
                enemyBars[offset].Anchor.gameObject.SetActive(false);
            }
        }

        internal Font Font => bossFont;
        internal ExpeditionRun Run => run;
        internal ExpeditionLevel[] Levels => levels;
        internal CharacterStatus BaseStats { get; private set; }
        internal string Notice => Time.unscaledTime < receiptUntil ? receipt : Time.time < rewardUntil ? reward : "";
        internal int LevelIndex => System.Array.IndexOf(levels, SelectedLevel);

        private void Start()
        {
            hasFocus = Application.isFocused;
            BaseStats = captain.Status.Copy();
            if (Integrated) godMode = showLevelSelector = false;
            captainBar = CreateBar(captainHealth, true);
            enemyBars.Add(CreateBar(enemyHealth, false));
            cameraRest = battleCamera.transform.position;
            effects = gameObject.AddComponent<ImpactEffects>();
            audioManager = GameManager.IsInstance ? GameManager.Instance.soundManager : null;
            if (!audioManager && TryGetComponent(out audioManager))
                audioManager.Init();

            effects.Initialize(impactShader, captain.GetComponent<SpriteRenderer>());
            effects.Backdrop=background;
            hitHandler = ShowHit;
            captain.Hit += hitHandler;
            captainStart = captain.transform.localPosition;
            enemyBar = enemyHealth.parent.parent;
            spawner = GetComponent<EnemySpawner>();
            LoadRun();
            if (owner == preview)
            {
                var data = Resources.Load<TextAsset>("Data/ItemData");
                var items = JsonConvert.DeserializeObject<DataWrapper<MaterialItem>>(data.text);
                previewItems = new Dictionary<string, MaterialItem>(items.items.Count);
                foreach (var item in items.items) previewItems.Add(item.AddressID, item);
            }
            if (Integrated && run != null) ApplyEquipment();
            if (SelectedLevel) SelectLevel(SelectedLevel);
            else if (!SelectLevel(initialLevelIndex))
                Debug.LogError("Assign a valid initial expedition level.", this);
        }

        // A menu can select a level before Start or replace a fight in progress.
        public bool SelectLevel(int index)
        {
            return levels != null && index >= 0 && index < levels.Length && SelectLevel(levels[index]);
        }

        public bool SelectLevel(ExpeditionLevel level)
        {
            if (!level || !level.IsValid()) return false;
            SelectedLevel = level;
            if (!spawner) return true;

            ReleaseEnemy();
            effects.Clear();
            spawner.LoadLevel(level);
            if (level.FinalBoss) effects.PrepareBoss();
            while (enemyBars.Count < spawner.Capacity)
            {
                var bar = Instantiate(enemyBar, transform, false);
                enemyBars.Add(new BrassHealthBar(bar));
            }
            enemyStart = spawner.StartPosition;
            bool resume = run != null && run.level == level.name && run.Transition == null;
            Disconnect();
            if (!resume)
            {
                if (run != null) DeliverDrops();
                recent.Clear();
                dealt = recovered = kills = 0;
                owner.expedition = run = CreateRun();
                if (Integrated) ApplyEquipment(fresh: true);
#if UNITY_EDITOR
                if(LabScene && level==gauntlet) { labActive=true; GodMode=false; }
                if (LabScene && labActive) ConfigureLab();
#endif
            }
            fractionalTicks = 0;
            Connect();
            return true;
        }

        private void ShowHit(Character attacker, SpriteRenderer body, double damage, bool heavy, float direction)
        {
            if (attacker is RiderGoblin && riderAudio) riderAudio.Stop();
            Impact(HitSound(attacker));
            effects.Play(body, damage, heavy, direction);
            if (heavy) shake = 0.14f;
        }

        private static string HitSound(Character attacker) => attacker switch
            {
                Captain => "CaptainCommonAttack",
                Slime => "SlimeAttack",
                Goblin => "GoblinAttack",
                RiderGoblin => "GoblinRiderAttack",
                _ => null
            };


        private ExpeditionRun run;
        private UserData owner;
        private double fractionalTicks;
        private bool paused, restoring;
        private const string PreviewKey = "Expedition.Test.Run.v1";
        private Phase phase => run.phase;
        private static long Now => System.DateTime.UtcNow.Ticks;

        private void LoadRun()
        {
#if UNITY_EDITOR
            if (LabScene)
            {
                owner = preview;
                gauntlet=UnityEditor.AssetDatabase.LoadAssetAtPath<ExpeditionLevel>("Assets/09. Expedition/03. Levels/Set Gauntlet.asset");
                if(gauntlet) levels=levels.Append(gauntlet).ToArray();
                return;
            }
#endif
            owner = GameManager.IsInstance ? GameManager.Instance.currentData : null;
            if (owner == null)
            {
                owner = preview;
                if (!Application.isBatchMode && PlayerPrefs.HasKey(PreviewKey))
                {
                    try
                    {
                        var saved = JsonConvert.DeserializeObject<PreviewSave>(PlayerPrefs.GetString(PreviewKey));
                        preview.expedition = saved.run;
                        preview.previewData.goldRef = saved.wallet;
                    }
                    catch (JsonException error) { Debug.LogWarning(error.Message); }
                }
            }
            run = owner.expedition;
            if (run == null) return;
            run.Settle(Now);
            if (!SelectedLevel)
                SelectedLevel = System.Array.Find(levels, l => l && l.name == run.level);
        }

        private sealed class PreviewSave
        {
            public ExpeditionRun run;
            public long wallet;
        }

        private void SaveRun()
        {
#if UNITY_EDITOR
            if (LabScene) return;
#endif
            if (run == null || Application.isBatchMode) return;
            if (owner == preview)
            {
                PlayerPrefs.SetString(PreviewKey, JsonConvert.SerializeObject(new PreviewSave
                    { run = run, wallet = preview.previewData.goldRef }));
                PlayerPrefs.Save();
            }
            else if (GameManager.IsInstance && GameManager.Instance.currentData == owner)
                GameManager.Instance.saveDataManager.StartSave();
        }

        private ExpeditionRun CreateRun()
        {
            var waves = new List<ExpeditionRun.Fighter[]>();
            for (int i = 0; i < SelectedLevel.GroupCount; i++)
            {
                var g = SelectedLevel[i];
                int size = g.together ? g.count : 1;
                for (int offset = 0; offset < g.count; offset += size)
                {
                    var group = new ExpeditionRun.Fighter[size + (g.companion ? 1 : 0)];
                    for (int j = 0; j < group.Length; j++)
                        group[j] = (j < size ? g.prefab : g.companion).CreateFighter(.9f + .51f * j);
                    waves.Add(group);
                }
            }
            var final = SelectedLevel.FinalBoss;
            if (final)
            {
                var party=new ExpeditionRun.Fighter[1+SelectedLevel.EscortCount];
                party[0]=final.CreateFighter(.55f);
                for(int j=1;j<party.Length;j++) party[j]=SelectedLevel.Escort.CreateFighter(.9f+.25f*j);
                waves.Add(party);
            }
            var next = new ExpeditionRun
            {
                level = SelectedLevel.name, hero = captain.CreateFighter(.4f), waves = waves.ToArray(),
                heal = SelectedLevel.RecoveryBetweenWaves,
                entrance = final ? ExpeditionRun.Countdown(final.EntranceDuration) : 0,
                death = final ? ExpeditionRun.Countdown(final.FallDuration + 1.65f) : 0,
                seed = run?.seed ?? (uint)System.Environment.TickCount,
                pending = run?.pending ?? 0, storedTicks = run?.storedTicks ?? 0,
                utc = Now
            };
            next.Restart();
            return next;
        }

        internal void RestoreSpeed() => captain.Status.attackSpeed = run.hero.stats.attackSpeed;

        internal void ApplyEquipment(bool fresh = false)
        {
            var guild = owner.guild;
            var weapon = owner.myWeapons.FirstOrDefault(guild.Equipped);
            var stats = guild.Stats(BaseStats, weapon);
            if (!fresh) stats.KeepHealth(run.hero.stats);
            // Keep the old attack in flight. The next swing uses the new period.
            run.hero.stats = stats;
            run.EquipSets(guild);
            run.hero.SetSpeed(stats.attackSpeed);
            captain.Status.attackSpeed = stats.attackSpeed;
            run.hero.contact = captain.CreateFighter(.4f).contact;
            System.Array.Resize(ref run.allies, guild.levels.Length);
            for (int i = 0; i < run.allies.Length; i++)
            {
                var member = guild.Stats(BaseStats, weapon, guild.levels[i]);
                var ally = run.allies[i];
                if (ally == null)
                {
                    run.allies[i] = ally = new ExpeditionRun.Fighter { initial = 30 + 7 * i };
                    ally.Ready(ally.initial);
                    run.DeployAlly(i);
                }
                else member.KeepHealth(ally.stats);
                ally.stats = member;
                ally.SetSpeed(member.attackSpeed * (.8 + .04 * i));
                ally.contact = 8;
            }
        }

        private readonly SpriteRenderer[] companions = new SpriteRenderer[GuildState.MaxMembers];
        private readonly float[] flashes = new float[GuildState.MaxMembers];

        private void DrawFormation()
        {
            for (int i=0; i<run.allies.Length; i++)
            {
                var unit = run.allies[i];
                var body = companions[i];
                if (!body)
                {
                    var sheet = Resources.Load<Texture2D>("Sprite/GuildMembers");
                    int w=sheet.width/2, h=sheet.height/2;
                    var rect=new Rect(i%2*w,(1-i/2)*h,w,h);
                    body = companions[i] = new GameObject(GuildState.Names[i]).AddComponent<SpriteRenderer>();
                    body.transform.SetParent(transform,false);
                    body.sprite=Sprite.Create(sheet,rect,new Vector2(.5f,.06f),h/.58f,0,SpriteMeshType.FullRect);
                    body.sortingOrder = i%2==0 ? -1 : 1;
                }
                body.enabled = unit.stats.CurrentHP > 0;
                if (!body.enabled) continue;
                // Keep the formation anchored to the path while the captain lunges.
                float reach = phase == Phase.Fighting && unit.age >= 0 && unit.age <= 16
                    ? .18f * Mathf.Sin(Mathf.PI*unit.age/16) : 0;
                float x = captain.Home.x - .39f - .39f*(i/2) - .14f*(i%2) + reach;
                if (phase == Phase.Fighting && unit.range > 0)
                    x = captainStart.x + Travel * encounterIndex + unit.x * .001f + reach;
                if (phase == Phase.Walking || phase == Phase.ClosingGap)
                    x += captain.transform.localPosition.x - captain.Home.x;
                body.transform.localPosition = new Vector3(x,captainStart.y + (i%2==0 ? .155f : -.14f),0);
                body.color = Color.Lerp(Color.white,new Color(1,.25f,.18f),Mathf.Clamp01((flashes[i]-Time.time)*6));
            }
        }

        // Follow horizontal attack and recoil, keeping the marker on the path during jumps.
        Vector3 TargetGround => enemy
            ? enemy.transform.position - Vector3.up * enemy.GroundLift
            : captain.transform.position + Vector3.right * .75f;

        private void Connect()
        {
            run.GodMode = godMode;
            run.Resolved = OnResolved;
            run.Ignite = _ => effects.Fuse();
            run.ArtistBlast = (index,corpse) =>
            {
                if(index<0) { effects.Fire(TargetGround,cloud:true); shake=.14f; }
                else effects.Fire(spawner.Active[index-run.front].transform.position+Vector3.up*.25f,corpse);
            };
            run.Swing = i => Actor(i).Swing();
            run.SupportHit = (i, damage) =>
            {
                Impact("CaptainCommonAttack");
                enemy.Status.Sync(run.Members[run.front].stats);
                effects.Play(enemy.GetComponent<SpriteRenderer>(),damage,false,1);
                reward = $"{GuildState.Names[i]}   ·   지원 공격  {damage:N0}";
                rewardUntil = Time.time + .5f;
            };
            run.Guard = (i, attacker) =>
            {
                Impact(HitSound(Actor(attacker)));
                flashes[i]=Time.time+.18f;
                reward = $"{GuildState.Names[i]}   ·   방어   HP {run.allies[i].stats.CurrentHP:N0}";
                rewardUntil = Time.time + .5f;
            };
            run.Hit = (i, damage, critical) =>
            {
                var target = i < 0 ? (Character)enemy : captain;
                target.Status.Sync(i < 0 ? run.Members[run.front].stats : run.hero.stats);
                Actor(i).Strike(target, damage, critical);
            };
            run.Kill = killed =>
            {
                reward = $"+{killed.gold} G    +1 {(killed.item == "MIron" ? "Iron" : killed.item)}";
                rewardUntil = Time.time + 2;
                DeliverDrops();
            };
            run.Transition = ChangeView;
            DeliverDrops();
            RebuildView();
        }

        private void Disconnect()
        {
            if (run == null) return;
            run.Resolved = null;
            run.Ignite = null;
            run.ArtistBlast = null;
            run.Swing = null;
            run.Guard = null;
            run.SupportHit = null;
            run.Hit = null;
            run.Kill = null;
            run.Transition = null;
            run.GodMode = false;
        }

        private Character Actor(int index) => index < 0 ? captain : spawner.Active[index];

        private void DeliverDrops()
        {
            if (Integrated && run.stoneDrops > 0)
            {
                owner.guild.stones = checked(owner.guild.stones + run.stoneDrops);
                run.stoneDrops = 0;
            }
            if (run.drops.Count == 0) return;
            foreach (var drop in run.drops)
            {
                if (owner != preview)
                    GameManager.Instance.userDataManager.GetItems(drop.Key, drop.Value);
                else if (previewItems.TryGetValue(drop.Key, out var item))
                    for (int i = 0; i < drop.Value; i++) preview.materials.Add(item);
            }
            run.drops.Clear();
        }

        private void OnApplicationQuit() => SaveRun();

        private void OnApplicationPause(bool value)
        {
            if (run == null || paused == value || !isActiveAndEnabled) return;
            paused = value;
            if (paused) { StopBattleAudio(); Disconnect(); SaveRun(); }
            else if (isActiveAndEnabled) Resume();
        }

        private void OnEnable()
        {
            paused = false;
            if (run != null) Resume();
        }

        private void Resume()
        {
            run.Settle(Now);
            Connect();
        }

        private void OnDisable()
        {
            StopBattleAudio();
            Disconnect();
            SaveRun();
            if (!effects || !battleCamera) return;
            battleCamera.transform.position = cameraRest;
            if (restSize > 0) battleCamera.orthographicSize = restSize;
            shake = 0;
        }

        private void OnDestroy()
        {
            foreach (var ally in companions)
                if (ally && ally.sprite) Destroy(ally.sprite);
            if (captain) captain.Hit -= hitHandler;
            if (spawner)
                foreach (var member in spawner.Active) member.Hit -= hitHandler;
        }

        private void ReleaseEnemy()
        {
            if (riderAudio) riderAudio.Stop();
            foreach (var member in spawner.Active) member.Hit -= hitHandler;
            foreach (var health in enemyBars)
            {
                var bar = health.Anchor;
                bar.gameObject.SetActive(false);
                bar.SetParent(transform, false);
            }
            spawner.Release();
            enemy = null;
            boss = null;
        }

        private void SpawnEnemy()
        {
            firstImpact = true;
            lastAspect = 0;
            enemy = spawner.SpawnNext(0);
            boss = enemy as BossEnemy;
            bossFill = 0;
            bossBar.Set(0, true);
            foreach (var member in spawner.Active) member.Hit += hitHandler;
            if(run.front==0) BindBars();
        }

        private void BindBars()
        {
            for (int i = 0; i < enemyBars.Count; i++)
            {
                var bar = enemyBars[i].Anchor;
                bool visible = (!boss || i>0) && i < spawner.Active.Count && spawner.Active[i].gameObject.activeSelf;
                bar.gameObject.SetActive(visible);
                if (visible)
                {
                    bar.SetParent(spawner.Active[i].transform, false);
                    enemyBars[i].Set(Ratio(run.Members[run.front+i].stats), true);
                }
            }
        }

        private Vector3 Formation(int index)
        {
            float x = Travel * encounterIndex + (boss && index==0 ? 0.19f : index * 0.51f + (run.Boss && index>0 ? .55f : 0));
            return enemyStart + new Vector3(x, index % 2 * 0.14f, 0);
        }

        private void RebuildView()
        {
            restoring = true;
            effects.Clear();
            ReleaseEnemy();
            spawner.Rewind();
            encounterIndex = run.wave;
            cameraRest.x = Travel * encounterIndex;
            captain.ResetRound(0);
            for (int i = 0; i < encounterIndex; i++)
            {
                spawner.SpawnNext(0);
                spawner.Release();
            }
            SpawnEnemy();
            for (int i = 0; i < run.front; i++)
            {
                enemy.Hit -= hitHandler;
                spawner.ReleaseFront();
                enemy = spawner.Active[0];
            }
            boss=enemy as BossEnemy;
            BindBars();
            PositionWave();
            if (phase == Phase.Walking || phase == Phase.ClosingGap)
                StartMoving();
            else if (phase == Phase.Appearing) boss.Appear();
            else if (phase == Phase.Dying || phase == Phase.Defeated || phase == Phase.Victory)
            {
                if (run.hero.stats.CurrentHP <= 0) captain.GetComponent<Animator>().Play("Die", 0, 0);
                else enemy.Fall();
                if (phase == Phase.Victory) { ReleaseEnemy(); captain.Celebrate(); }
            }
            RenderPhase();
            restoring = false;
        }

        private void PositionWave()
        {
            captain.StandAt(captainStart + Vector3.right * (Travel * encounterIndex + run.front * .51f), 0);
            captain.Status.Sync(run.hero.stats);
            for (int i = 0; i < spawner.Active.Count; i++)
            {
                var member = spawner.Active[i];
                member.ExtraReach = 0;
                member.StandAt(Formation(run.front + i), 0);
                member.Status.Sync(run.Members[run.front + i].stats);
                if (i > 0 && !member.Alive)
                {
                    member.gameObject.SetActive(false);
                    enemyBars[i].Anchor.gameObject.SetActive(false);
                }
            }
        }

        private void ChangeView(Phase next)
        {
            if (Integrated && run.clears > 0)
                owner.guild.unlocked = Mathf.Max(owner.guild.unlocked, Mathf.Min(levels.Length - 1, LevelIndex + 1));
            if (next == Phase.Walking)
            {
                walkFrom = captain.transform.localPosition;
                ReleaseEnemy();
                if (run.wave == 0)
                {
                    // Rebase actors together at the loop boundary, keeping their screen positions.
                    walkFrom.x -= Travel * run.waves.Length;
                    spawner.Rewind();
                    effects.Clear();
                    captain.ResetRound(0);
                }
                encounterIndex = run.wave;
                SpawnEnemy();
                captain.Status.Sync(run.hero.stats);
                StartMoving();
            }
            else if (next == Phase.ClosingGap)
            {
                walkFrom = captain.transform.localPosition;
                while (spawner.Active.Count > run.Members.Length - run.front)
                {
                    spawner.Active[0].Hit -= hitHandler;
                    spawner.ReleaseFront();
                }
                enemy = spawner.Active[0];
                boss=enemy as BossEnemy;
                BindBars();
                StartMoving();
            }
            else if (next == Phase.Fighting || next == Phase.Appearing)
            {
                if (!captain.Alive && run.wave == 0 && run.front == 0)
                {
                    RebuildView();
                    if (!run.Boss) return;
                }
                cameraRest.x = Travel * encounterIndex;
                if (run.front == 0) PositionWave();
                else
                {
                    captain.StandAt(walkTo, 0);
                    for (int i = 0; i < spawner.Active.Count; i++)
                        spawner.Active[i].ExtraReach = 0;
                }
                if (next == Phase.Appearing)
                {
                    throttleStarted = false;
                    boss.Appear();
                    if (boss is RiderGoblin && audioManager)
                    {
                        if (!riderAudio)
                        {
                            riderAudio = gameObject.AddComponent<AudioSource>();
                            riderAudio.playOnAwake = false;
                        }
                        Cue("GoblinRiderAppear");
                    }
                }
            }
            else if (next == Phase.Victory)
            {
                effects.Clear();
                effects.Cue(30);
                ReleaseEnemy();
                captain.Celebrate();
            }
            else if (next == Phase.Dying || next == Phase.Defeated)
            {
                if (run.hero.stats.CurrentHP > 0)
                {
                    enemy.Fall();
                    if (!boss) enemyBars[0].Anchor.gameObject.SetActive(false);
                }
            }
        }

        private void StartMoving()
        {
            walkTo = captainStart + Vector3.right * (Travel * encounterIndex + .51f * run.front);
            if (restoring) walkFrom = walkTo - Vector3.right * (phase == Phase.Walking ? Travel : .51f);
            captain.Walk();
            if (phase == Phase.Walking)
                foreach (var member in spawner.Active) member.Walk();
        }

        private void RenderPhase()
        {
            float time = run.elapsed / (float)ExpeditionRun.Hz;
            if (phase == Phase.Walking)
            {
                float progress = Mathf.Clamp01(time / Travel);
                cameraRest.x = Travel * (encounterIndex - 1 + progress);
                captain.transform.localPosition = Vector3.Lerp(walkFrom, walkTo, progress);
                for (int i = 0; i < spawner.Active.Count; i++)
                    spawner.Active[i].transform.localPosition = Formation(i) + Vector3.right * 1.35f * (1 - progress);
            }
            else if (phase == Phase.ClosingGap)
                captain.transform.localPosition = Vector3.Lerp(walkFrom, walkTo, Mathf.SmoothStep(0, 1, time / .36f));
            else if (phase == Phase.Appearing)
            {
                float t = Mathf.Clamp01(time / boss.EntranceDuration);
                bossFill = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .94f, t));
                boss.transform.localPosition = Formation(0) + Vector3.left * (.16f * Mathf.Sin(t * Mathf.PI));
                effects.Dust(boss.transform.position + Vector3.right * .37f, Mathf.Sin(t * Mathf.PI));
            }
            else if (phase == Phase.Dying)
            {
                bossFill = 0;
                float dissolve = time - boss.FallDuration;
                if (dissolve >= 0) effects.Dissolve(boss.Body, dissolve);
                captain.Recover(time);
            }
            else if (phase == Phase.Defeated && captain.Alive)
            {
                enemy.FadeOut(time);
                captain.Recover(time);
                for (int i = 1; i < spawner.Active.Count; i++) spawner.Active[i].Recover(time);
            }
            else if (phase == Phase.Fighting)
            {
                captain.Present(run.hero, restoring);
                if (run.hero.range > 0)
                    captain.transform.localPosition += Vector3.right * ((run.hero.x - run.front * 510) * .001f);
                for (int i = 0; i < spawner.Active.Count; i++)
                {
                    if (!spawner.Active[i].gameObject.activeSelf) continue;
                    int n = run.front + i;
                    var actor = run.Members[n];
                    spawner.Active[i].Present(actor, restoring);
                    int start = 1100 + (run.Boss ? 190 : n * 510);
                    if (actor.range > 0)
                        spawner.Active[i].transform.localPosition += Vector3.right * ((actor.x - start) * .001f);
                }
                if (boss) bossFill = Ratio(run.Members[0].stats);
                if (boss is RiderGoblin rider)
                {
                    bool charging = rider.Charge > 0;
                    if (charging && !throttleStarted && audioManager && riderAudio)
                        Cue("GoblinRiderThrottle");
                    throttleStarted = charging;
                    effects.Dust(rider.transform.position + Vector3.right * .37f, rider.Charge);
                }
            }
        }

        private void FitBackground()
        {
            float aspect = battleCamera.aspect;
            if (Mathf.Approximately(aspect, lastAspect)) return;
            lastAspect = aspect;
            const float forestWidth = 4.65f;
            float width = spawner.Capacity>=5 ? 7.8f : spawner.Capacity > 1 || SelectedLevel.FinalBoss ? forestWidth : 3.5f;
            float height = Mathf.Max(4.8f, width / aspect);
            restSize = height / 2;
            // Match Forest's apparent effect size when the camera pulls back for escorts.
            effects.FxScale = 1.1f * Mathf.Max(1, height / Mathf.Max(4.8f, forestWidth / aspect));
            // Both sprites share a path center at 69% from the top. Allow for camera shake.
            float artHeight = height + 0.1f;
            cameraRest.y = artHeight * 0.19f - 0.9f;
            if (Integrated) cameraRest.y -= height * .115f;
            if (!trail)
            {
                trail = Instantiate(background, background.transform.parent);
                trail.name = "Forest Trail";
                trail.sprite = trailSprite;
                trail.sortingOrder = background.sortingOrder + 1;
            }

            Vector2 size = background.sprite.bounds.size;
            float scale = artHeight / size.y;
            tileWidth = size.x * scale;
            int pairs = Mathf.CeilToInt((height * aspect + 0.1f) / (2 * tileWidth));
            FitLayer(background, scale, pairs);
            FitLayer(trail, scale, pairs);
        }

        private static void FitLayer(SpriteRenderer layer, float scale, int pairs)
        {
            layer.drawMode = SpriteDrawMode.Tiled;
            layer.tileMode = SpriteTileMode.Continuous;
            Vector2 size = layer.sprite.bounds.size;
            layer.size = new Vector2(size.x * (2 * pairs + 1), size.y);
            layer.transform.localScale = Vector3.one * scale;
        }

        private void ScrollLayer(SpriteRenderer layer, float speed)
        {
            // Derive phase from travel so retries and restored runs show the same scenery.
            double distance = (double)run.clears * run.waves.Length * Travel + cameraRest.x;
            float offset = (float)System.Math.IEEERemainder(distance * speed, tileWidth);
            layer.transform.position = new Vector3(cameraRest.x - offset, cameraRest.y + (Integrated ? restSize * .23f : 0), 0);
        }

        private Vector3 BossFraming()
        {
            float zoom = 0;
            if (boss && (phase == Phase.Appearing || phase == Phase.Dying))
            {
                float t = (float)run.elapsed / (run.elapsed + run.remaining);
                float push = Mathf.SmoothStep(0, 1, t / .28f);
                float pull = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.62f, 1, t));
                zoom = push * pull * (phase == Phase.Appearing ? .18f : .22f);
            }

            battleCamera.orthographicSize = restSize * (1 - zoom);
            if (zoom == 0) return cameraRest;
            // Keep both fighters in frame while bringing the boss closer.
            Vector3 focus = Formation(0) + Vector3.up * .55f;
            focus.z = cameraRest.z;
            return Vector3.Lerp(cameraRest, focus, zoom);
        }

        private void Update()
        {
            if (!spawner.CurrentLevel || run == null || paused) return;
            FitBackground();
            run.GodMode = godMode;
            // A test or recording can drive the presentation with a fixed capture clock.
            float seconds = Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
#if UNITY_EDITOR
            if (LabScene) { seconds *= labSpeed; effects.speed=labSpeed; }
#endif
            effects.heroTier=run.heroSet.two;
            effects.artTier=run.artist.two;
            effects.swordTier=run.swordsman.two;
            fractionalTicks += seconds * (double)ExpeditionRun.Hz;
            int ticks = (int)fractionalTicks;
            fractionalTicks -= ticks;
            var previous = phase;
            int before = run.elapsed;
            catchingUp = ticks > 4;
            run.Advance(ticks);
            run.utc = System.Math.Max(run.utc, Now);
            if (audioManager && previous == phase)
            {
                if (phase == Phase.Victory && before < 61 && run.elapsed >= 61)
                    Cue("LevelVictory");
                if (phase == Phase.Dying && before < 54 && run.elapsed >= 54)
                    Cue("BossDissolve");
            }
            RenderPhase();
            if (Integrated) DrawFormation();
#if UNITY_EDITOR
            if (LabScene && labActive) DrawFormation();
#endif
            ScrollLayer(background, forestSpeed);
            ScrollLayer(trail, 1f);
            shake = Mathf.Max(0, shake - seconds);
            float strength = effects.shakeOn ? shake / 0.14f : 0;
            battleCamera.transform.position = BossFraming() + new Vector3(
                Mathf.Sin(shake * 155), Mathf.Cos(shake * 103) * 0.45f, 0) * (strength * 0.034f);
            effects.TargetFrame(run, TargetGround, enemy ? enemy.GetComponent<SpriteRenderer>().bounds.center : TargetGround);
            effects.SetStorm(run.swordsman.boltsLeft>0);
            effects.WhiteNight(run.heroSet.until>run.fightingTicks && run.hero.stats.CurrentHP>0);
            captainBar.Set(Ratio(run.hero.stats));
            if (boss) bossBar.Set(bossFill);
            for (int i = boss ? 1 : 0; i < spawner.Active.Count; i++)
                    enemyBars[i].Set(Ratio(run.Members[run.front+i].stats));
        }

        internal void Collect() => TryCollect(run.pending,run.storedTicks);

        internal bool TryCollect(long amount, int stored)
        {
            if (amount <= 0 || amount > run.pending || stored < 0 || stored > run.storedTicks) return false;
            run.pending -= amount;
            run.storedTicks -= stored;
            if (owner != preview)
            {
                var game = GameManager.Instance;
                if (game.currentData != owner || amount > long.MaxValue - game.gold.Value)
                {
                    run.pending += amount;
                    run.storedTicks += stored;
                    return false;
                }
                bool committed = false;
                try
                {
                    committed = game.traitService.TrySaveAction(() => game.userDataManager.GetGold(amount));
                }
                finally
                {
                    if (!committed)
                    {
                        run.pending += amount;
                        run.storedTicks += stored;
                        receipt = "저장 실패 · 다시 시도해 주세요";
                        receiptUntil = Time.unscaledTime + 2;
                    }
                }
                if (!committed) return false;
            }
            else
            {
                preview.previewData.goldRef += amount;
                SaveRun();
            }
            receipt = $"+{amount:N0} 골드 수거 완료";
            receiptUntil = Time.unscaledTime + .9f;
            return true;
        }

        private void DrawIncome(float screenWidth, float bottom)
        {
            incomeLabel ??= new GUIStyle(GUI.skin.label)
            {
                font = bossFont, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(), normal = { textColor = Color.white }
            };
            float width = Mathf.Min(450, screenWidth - 16);
            float x = (screenWidth - width) / 2;
            float y = bottom - 88;
            var previous = GUI.color;
            var gold = new Color(1f, .79f, .36f);
            GUI.color = gold;
            GUI.DrawTexture(new Rect(x, y, width, 78), Texture2D.whiteTexture);
            GUI.color = new Color(.105f, .085f, .14f);
            GUI.DrawTexture(new Rect(x + 2, y + 2, width - 4, 74), Texture2D.whiteTexture);
            long amount = run.pending;
            double goldPerHour = run.Hourly;
            float buttonWidth = Mathf.Min(104, width * .28f);
            float labelWidth = width - buttonWidth - 32;
            GUI.color = Color.white;
            incomeLabel.fontSize = width < 350 ? 12 : 15;
            GUI.Label(new Rect(x + 14, y + 8, labelWidth, 25),
                run.Full ? "보관함 가득 참 · 8시간" : $"시간당 평균 {goldPerHour:N0} 골드", incomeLabel);
            GUI.color = gold;
            incomeLabel.fontSize = width < 350 ? 16 : 20;
            GUI.Label(new Rect(x + 14, y + 33, labelWidth, 33),
                $"수거 가능  {amount:N0} 골드", incomeLabel);
            if (Time.unscaledTime < receiptUntil)
            {
                incomeLabel.fontSize = 15;
                GUI.Label(new Rect(x + 14, y - 32, width - 28, 30), receipt, incomeLabel);
                incomeLabel.fontSize = width < 350 ? 16 : 20;
            }

            var button = new Rect(x + width - buttonWidth - 12, y + 13, buttonWidth, 52);
            GUI.color = amount > 0 ? gold : new Color(.34f, .32f, .39f);
            GUI.DrawTexture(button, Texture2D.whiteTexture);
            GUI.color = amount > 0 ? new Color(.15f, .09f, .04f) : Color.white;
            incomeLabel.alignment = TextAnchor.MiddleCenter;
            GUI.Label(button, "수거", incomeLabel);
            incomeLabel.alignment = TextAnchor.MiddleLeft;
            GUI.color = previous;
            GUI.color = gold;
            GUI.DrawTexture(new Rect(x, y + 75, width * run.storedTicks / ExpeditionRun.Capacity, 3), Texture2D.whiteTexture);
            GUI.color = previous;
            if (amount > 0 && GUI.Button(button, GUIContent.none, GUIStyle.none))
                Collect();
        }

        private void OnGUI()
        {
            if (run == null || paused || Covered || Transitioning) return;
            if (Event.current.type == EventType.Repaint && captainBar != null)
            {
                captainBar.DrawOverhead(battleCamera);
                if (!boss)
                    foreach (var bar in enemyBars) bar.DrawOverhead(battleCamera);
                else if (BossVisible)
                    bossBar.DrawBoss(boss.DisplayName, bossFont);
            }
            if (Integrated) return;
            var previousMatrix = GUI.matrix;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 480f, Screen.height / 540f), 1, 3);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float screenWidth = Screen.width / scale;
            if (showLevelSelector && levels != null)
            {
                var color = GUI.color;
                GUI.color = new Color(0.065f, 0.06f, 0.11f, 0.84f);
                GUI.DrawTexture(new Rect(6, 48, 118, 8 + (levels.Length + 1) * 36), Texture2D.whiteTexture);
                GUI.color = color;
                for (int i = 0; i < levels.Length; i++)
                {
                    var level = levels[i];
                    if (!level) continue;
                    GUI.enabled = level != SelectedLevel;
                    if (GUI.Button(new Rect(10, 52 + 36 * i, 110, 32), level.name))
                        SelectLevel(i);
                }
                GUI.enabled = true;
                GUI.backgroundColor = godMode ? new Color(1, 0.77f, 0.24f) : Color.white;
                if (GUI.Button(new Rect(10, 52 + 36 * levels.Length, 110, 32), godMode ? "God Mode ON" : "God Mode OFF"))
                    GodMode = !GodMode;
                GUI.backgroundColor = Color.white;
            }
#if UNITY_EDITOR
            if (LabScene && GUI.Button(new Rect(10,56+36*(levels.Length+1),110,34),"Battle Lab"))
                OpenLab();
#endif
            float width = Mathf.Min(screenWidth, 320);
            if (Time.time < rewardUntil)
                GUI.Box(new Rect((screenWidth - width) / 2, 12, width, 30), reward);
            else if (phase == Phase.Finished && owner == preview)
                GUI.Box(new Rect((screenWidth - width) / 2, 12, width, 30),
                    $"Test inventory    {preview.materials.Count} items    {preview.previewData.goldRef} G");
            float bottom = (Screen.height - Screen.safeArea.yMin) / scale;
            DrawIncome(screenWidth, bottom);
            if (phase == Phase.Finished &&
                GUI.Button(new Rect((screenWidth - 160) / 2, bottom - 170, 160, 44), "Replay"))
                run.Restart();
            GUI.matrix = previousMatrix;
        }

        private static float Ratio(CharacterStatus status) => (float)(status.CurrentHP / status.maxHP);

        private static BrassHealthBar CreateBar(Transform fill, bool ally)
        {
            Transform anchor = fill.parent.parent;
            foreach (var sprite in anchor.GetComponentsInChildren<SpriteRenderer>(true))
                sprite.enabled = false;
            return new BrassHealthBar(anchor, ally);
        }
    }
}
