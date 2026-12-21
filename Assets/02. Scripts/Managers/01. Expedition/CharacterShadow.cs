using UnityEngine;

namespace Expedition
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
    public sealed class CharacterShadow : MonoBehaviour
    {
        [SerializeField] private ShadowProfile profile;
        private SpriteRenderer body, diffuse, contact, rear;
        private Animator animator;
        private Character owner;
        private float fade = 1;

        private static readonly int Walk = Animator.StringToHash("Walk");
        private static readonly int Attack = Animator.StringToHash("Attack");
        private static readonly int Appear = Animator.StringToHash("Appear");
        private static readonly int Hit = Animator.StringToHash("Hit");
        private static readonly int OnHit = Animator.StringToHash("OnHit");

        private void Awake()
        {
            owner = GetComponent<Character>();
            body = GetComponent<SpriteRenderer>();
            animator = GetComponent<Animator>();
            diffuse = Layer("Ground shadow", 2);
            contact = Layer(profile.wheelSpacing > 0 ? "Front contact" : "Contact", 1);
            if (profile.wheelSpacing > 0) rear = Layer("Rear contact", 1);
        }

        private SpriteRenderer Layer(string title, int offset)
        {
            var layer = new GameObject(title).AddComponent<SpriteRenderer>();
            layer.gameObject.layer = gameObject.layer;
            layer.transform.SetParent(transform, false);
            layer.sprite = profile.ellipse;
            layer.sortingLayerID = body.sortingLayerID;
            layer.sortingOrder = body.sortingOrder - offset;
            return layer;
        }

        private void OnEnable() => fade = 1;

        private void OnDisable()
        {
            if (diffuse) diffuse.enabled = false;
            if (contact) contact.enabled = false;
            if (rear) rear.enabled = false;
        }

        private void Place(SpriteRenderer layer, float x, float width, float depth, Color color, float opacity)
        {
            color.a *= opacity * fade;
            layer.enabled = body.enabled && color.a > 0.001f;
            if (!layer.enabled) return;
            layer.color = color;
            layer.transform.localPosition = new Vector3(x, -owner.GroundLift / transform.lossyScale.y, 0);
            // The shared 48 x 12 sprite is one unit wide at 48 PPU.
            layer.transform.localScale = new Vector3(width, depth * 4, 1);
        }

        private void LateUpdate()
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            int pose = state.shortNameHash;
            float t = Mathf.Clamp01(state.normalizedTime);
            if (!owner.Alive && owner is Enemy && !rear)
                fade = body.color.a;
            else if (!owner.Alive && rear)
                fade = Mathf.MoveTowards(fade, 0, Time.deltaTime / 1.1f);
            else fade = 1;

            float step = pose == Walk ? Mathf.Cos(state.normalizedTime * 4 * Mathf.PI) : 0;
            float thrust = pose == Attack ? Mathf.Sin(t * Mathf.PI) : 0;
            float hit = pose == Hit || pose == OnHit ? 1 - t : 0;
            float width = profile.width;
            if (rear)
            {
                // RiderGoblin uses a 16-frame attack and a 12-frame entrance.
                float lift = pose == Attack ? WheelLift(t * 16, 0, 4, 9, 12) :
                    pose == Appear ? WheelLift(t * 12, 0, 2, 5, 7) : 0;
                float half = profile.wheelSpacing * 0.5f;
                float dash = pose == Attack ? Mathf.Clamp01(1 - Mathf.Abs(t * 16 - 12) / 2) : 0;
                Place(diffuse, half * lift * 0.24f, width * (1 - lift * 0.12f + dash * 0.12f),
                    width * 0.14f, profile.diffuse, 1 - lift * 0.18f);
                Place(contact, -half + lift * half * 0.35f, width * (0.26f + dash * 0.06f),
                    width * 0.082f, profile.contact, Mathf.Clamp01(1 - 3 * lift));
                Place(rear, half, width * (0.26f + 0.06f * lift), width * 0.082f,
                    profile.contact, 1 + lift * 0.45f);
                return;
            }

            float air = Mathf.Clamp01(owner.GroundLift / 0.14f);
            float land = profile.squashOnLanding && pose == Attack
                ? Mathf.Clamp01(1 - Mathf.Abs(t - 0.82f) / 0.16f) : 0;
            float stretch = 1 + step * 0.055f + thrust * 0.12f + land * 0.2f - hit * 0.08f;
            float center = profile.center + profile.attackDirection * thrust * width * 0.065f;
            if (!owner.Alive && owner is Captain)
            {
                float kneel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.7f, t));
                center += 0.12f * kneel;
                stretch += 0.27f * kneel;
            }
            if (!owner.Alive && owner is Goblin)
            {
                float fall = Mathf.SmoothStep(0, 1, t / 0.62f);
                center += 0.25f * fall;
                stretch += 0.42f * fall;
            }
            if (!owner.Alive && profile.squashOnLanding)
                fade *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.23f, 0.62f, t));
            Place(diffuse, center, width * stretch * (1 - air * 0.34f), width * 0.23f,
                profile.diffuse, 1 - air * 0.46f);
            Place(contact, center, width * (0.63f + step * 0.12f + land * 0.2f) * stretch,
                width * 0.115f, profile.contact, 1 - air);
        }

        private static float WheelLift(float frame, float start, float high, float drop, float end)
        {
            return Mathf.InverseLerp(start, high, frame) * (1 - Mathf.InverseLerp(drop, end, frame));
        }
    }
}
