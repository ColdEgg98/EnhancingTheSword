using TMPro;
using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects : MonoBehaviour
    {
        private sealed class Burst
        {
            public SpriteRenderer target;
            public Material original;
            public SpriteRenderer ring;
            public SpriteRenderer[] fragments = new SpriteRenderer[16];
            public TextMeshPro label;
            public Vector3 center;
            public float age, direction, rise;
            public double frameDamage;
            public bool heavy;
        }

        private readonly System.Collections.Generic.List<Burst> bursts = new();
        private SpriteRenderer captainBody;
        private readonly Material[] materials = new Material[10];
        private Sprite quad;
        public void Initialize(Shader shader, SpriteRenderer captain)
        {
            quad = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0,
                Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                Vector2.one * 0.5f, Texture2D.whiteTexture.width, 0, SpriteMeshType.FullRect);
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = new Material(shader);
                materials[i].SetFloat("_Mode", i);
            }
            captainBody = captain;
            PrepareVfx();
            bursts.Add(CreateBurst());
            bursts.Add(CreateBurst());
        }

        private SpriteRenderer MakeSprite(string title, int mode)
        {
            var sprite = new GameObject(title).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform, false);
            sprite.enabled = false;
            sprite.sprite = quad;
            sprite.sharedMaterial = materials[mode];
            sprite.sortingOrder = mode == 2 ? 1 : 3;
            return sprite;
        }

        private Burst CreateBurst()
        {
            var b = new Burst { age = 0.7f };
            b.ring = MakeSprite("Shockwave", 1);
            for (int i = 0; i < b.fragments.Length; i++)
                b.fragments[i] = i < 10 ? MakeSprite("Shard", 3) : MakeSprite("Dust", 2);
            b.label = new GameObject("Damage").AddComponent<TextMeshPro>();
            b.label.transform.SetParent(transform, false);
            b.label.rectTransform.sizeDelta = new Vector2(1.5f, 0.6f);
            b.label.alignment = TextAlignmentOptions.Center;
            b.label.fontStyle = FontStyles.Bold;
            b.label.sortingOrder = 10;
            b.label.outlineColor = new Color32(48, 21, 18, 255);
            b.label.outlineWidth = 0.24f;
            var mat=b.label.fontMaterial;
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor",new Color(.1f,.045f,.02f,.98f));
            mat.SetFloat("_UnderlayOffsetY",-.42f);
            mat.SetFloat("_UnderlayDilate",.48f);
            b.label.enabled = false;
            return b;
        }

        Burst ForTarget(SpriteRenderer target)
        {
            if (target == captainBody) return bursts[0];
            Burst free = null;
            for (int i=1;i<bursts.Count;i++)
            {
                if (bursts[i].target == target) return bursts[i];
                if (bursts[i].age >= .7f) free = bursts[i];
            }
            if (free != null) return free;
            var extra = CreateBurst();
            bursts.Add(extra);
            return extra;
        }

        public void Play(SpriteRenderer target, double damage, bool heavy, float direction, int position = 0)
        {
            var b = ForTarget(target);
            b.frameDamage = b.target == target && b.age == 0 ? b.frameDamage + damage : damage;
            b.rise = (position % 2) * .36f;
            if (b.target != target)
            {
                if (b.target && b.target.sharedMaterial == materials[0]) b.target.sharedMaterial = b.original;
                b.target = target;
                b.original = target.sharedMaterial;
            }
            b.center = target.bounds.center;
            b.direction = direction;
            b.heavy = heavy;
            b.age = 0;
            target.sharedMaterial = materials[0];
            b.label.text = b.frameDamage.ToString("0.##");
            b.label.fontSize = heavy ? 3.7f : 2.9f;
            b.label.color = heavy ? new Color(1, 0.69f, 0.12f) : Color.white;
            b.label.enabled = true;
            Draw(b);
        }

        public void Tint(SpriteRenderer target,Color color)
        {
            foreach(var b in bursts)if(b.target==target)b.label.color=color;
        }

        private void LateUpdate()
        {
            delta=Time.deltaTime*speed+stepTime;stepTime=0;
            RenderVfx();
            RenderBeam();
            AnimateArcs();
            foreach (var b in bursts)
            {
                if (b.age >= 0.7f) continue;
                b.age += delta;
                Draw(b);
            }
        }

        private void Draw(Burst b)
        {
            float t = b.age;
            if (t >= (b.heavy ? 0.105f : 0.08f) && b.target.sharedMaterial == materials[0])
                b.target.sharedMaterial = b.original;

            b.ring.enabled = b.heavy && t < 0.26f;
            if (b.ring.enabled)
            {
                float fade = 1 - t / 0.26f;
                b.ring.transform.position = b.center;
                b.ring.transform.localScale = Vector3.one * FxScale * (1.65f - 1.45f * fade * fade);
                b.ring.color = new Color(1, 0.54f, 0.08f, fade);
            }

            for (int i = 0; i < b.fragments.Length; i++)
            {
                var part = b.fragments[i];
                bool dust = i >= 10;
                float u = t / (dust ? 0.39f : 0.26f);
                part.enabled = u < 1 && (b.heavy || i % 2 == 0);
                if (!part.enabled) continue;
                float angle = i * 2.4f;
                float x = Mathf.Cos(angle) + 0.45f;
                float y = Mathf.Sin(angle);
                float spread = FxScale * (b.heavy ? 0.63f : 0.43f) * (1 - (1-u)*(1-u));
                Vector3 pos = b.center + Vector3.right * (b.direction * x * spread);
                if (dust)
                {
                    pos.y = b.target.transform.position.y + 0.04f + u * (0.14f + y * 0.1f);
                    part.transform.localScale = Vector3.one * FxScale * (0.14f + u * 0.35f);
                    part.color = new Color(0.91f, 0.79f, 0.59f, 0.65f * (1-u));
                }
                else
                {
                    pos.y += (y + 0.45f) * spread - 0.37f * u * u;
                    part.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(y + 0.45f,
                        x * b.direction) * Mathf.Rad2Deg + u * 55);
                    part.transform.localScale = new Vector3(0.18f, 0.055f, 1) * FxScale * (1-u);
                    part.color = i % 3 == 0 ? Color.white : new Color(1, 0.65f, 0.16f);
                }
                part.transform.position = pos;
            }

            b.label.enabled = numbers && t < 0.7f;
            b.label.alpha = 1 - Mathf.InverseLerp(0.43f, 0.7f, t);
            b.label.transform.position = b.center + new Vector3(b.direction * 0.1f,
                0.38f + b.rise + 1.55f * t - 1.05f * t * t, 0);
            b.label.transform.localScale = Vector3.one * (1 + 0.35f * Mathf.Clamp01(1-t/0.14f));
        }

        public void Clear()
        {
            if(sparks)sparks.Clear();
            foreach(var note in notices)note.text.enabled=false;
            clock+=1;
            foreach(var s in pool)s.enabled=false;
            RestoreBackdrop();waveEnd=wingEnd=0;
            clips.Clear();night=storm=false;previewNight=previewStorm=previewMissile=0;
            remaining=0;
            AnimateArcs(true);
            ClearArt();
            WhiteNight(false);
            if (particles != null)
                foreach (var p in particles) p.enabled = false;
            if (fallen)
            {
                fallen.enabled = true;
                fallen.sharedMaterial = former;
                fallen = null;
            }
            foreach (var b in bursts)
            {
                if (b.target) b.target.sharedMaterial = b.original;
                b.target = null;
                b.age = 0.7f;
                b.label.enabled = b.ring.enabled = false;
                foreach (var part in b.fragments) part.enabled = false;
            }
        }

        private SpriteRenderer[] particles;
        private SpriteRenderer fallen;
        private Material former;
        private static readonly int Whiteout = Shader.PropertyToID("_Whiteout");

        public void PrepareBoss()
        {
            if (particles != null) return;
            particles = new SpriteRenderer[36];
            for (int i = 0; i < particles.Length; i++)
            {
                particles[i] = MakeSprite("Boss particle", 4);
                particles[i].sortingOrder = 6;
            }
        }

        public void Dust(Vector3 wheel, float charge)
        {
            for (int i = 0; i < 10; i++)
            {
                var p = particles[i];
                p.enabled = charge > 0;
                if (!p.enabled) continue;
                p.sharedMaterial = materials[2];
                float u = Mathf.Repeat(Time.time * 2.8f + i * 0.37f, 1);
                p.transform.position = wheel + new Vector3(u * (0.32f + i * 0.033f), u*u*(0.13f + i*0.027f), 0);
                p.transform.localScale = Vector3.one * (0.09f + u * 0.24f);
                p.color = new Color(1, 0.82f, 0.55f, charge * (1-u));
            }
        }

        public void Dissolve(SpriteRenderer body, float time)
        {
            if (!fallen)
            {
                fallen = body;
                former = body.sharedMaterial;
                body.sharedMaterial = materials[5];
            }
            materials[5].SetFloat(Whiteout, Mathf.Clamp01(time / 0.32f));
            body.enabled = time < 0.54f;
            var center = body.transform.position + Vector3.up * 0.34f;
            for (int i = 0; i < particles.Length; i++)
            {
                int wave = i / 12;
                float t = time - 0.42f - wave * 0.155f;
                var p = particles[i];
                p.enabled = t >= 0 && t < 0.88f;
                if (!p.enabled) continue;
                float angle = i * Mathf.PI / 6 + wave * 0.27f;
                float size = (i % 2 == 0 ? 0.21f : 0.13f) * (1 - Mathf.SmoothStep(0,1,t / 0.88f));
                p.sharedMaterial = materials[4];
                p.transform.position = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0)
                    * (0.06f + t * (3.2f - wave * 0.64f));
                p.transform.localScale = Vector3.one * size;
                p.color = Color.white;
            }
        }

        private void OnDestroy()
        {
            foreach (var b in bursts)
                if (b != null && b.target) b.target.sharedMaterial = b.original;
            foreach (var material in materials) Destroy(material);
            foreach(var s in art) Destroy(s);
            RestoreBackdrop();
            Destroy(quad);

        }
    }
}
