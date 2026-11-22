using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>Dresses the playable body as the chosen character before anything animates.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class CharacterSpawner : MonoBehaviour
    {
        public CharacterRoster Roster;
        public FrameAnimator Animator;
        public GameObject ScarfTail;

        void Awake()
        {
            if (Roster == null) return;
            var e = Roster.Find(CharacterRoster.ChosenId());
            if (e == null) return;
            if (Animator != null && e.Art != null) Animator.Art = e.Art;
            if (ScarfTail != null) ScarfTail.SetActive(e.ScarfTail);
            gameObject.name = e.DisplayName;
        }

        /// <summary>Capture switch (-ochre-spawn X / ?ochre-spawn=X): start standing on the ground at x, so a stationary view
        /// of a district can be held without walking there first. Changes nothing else; no save is touched.</summary>
        void Start()
        {
            var v = LaunchArgs.Value("ochre-spawn");
            if (string.IsNullOrEmpty(v) || !float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)) return;
            var body = GetComponentInParent<PlatformerController>() ?? FindAnyObjectByType<PlatformerController>();
            if (body == null) return;
            var hit = Physics2D.Raycast(new Vector2(x, 14f), Vector2.down, 30f, body.WorldMask);
            if (hit.collider != null) body.Teleport(new Vector2(x, hit.point.y));
        }
    }
}
