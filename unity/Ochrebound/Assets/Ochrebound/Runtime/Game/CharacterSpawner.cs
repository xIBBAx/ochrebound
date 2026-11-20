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
    }
}
