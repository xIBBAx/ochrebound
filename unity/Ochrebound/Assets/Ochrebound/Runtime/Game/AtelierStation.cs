using TMPro;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>The dyer's stall in the Paper Market: interact to open the Atelier on the player, in the town itself.
    /// Movement pauses while it is open.</summary>
    public sealed class AtelierStation : MonoBehaviour
    {
        public Atelier Panel; public PlatformerController Body; public DyeApplier PlayerDye; public float Radius = 1.4f;
        public TextMeshPro Prompt;

        void Update()
        {
            if (Body == null || Panel == null) return;
            bool near = Vector2.Distance(Body.Position, transform.position) < Radius;
            if (Prompt != null) Prompt.alpha = Mathf.MoveTowards(Prompt.alpha, near && !Panel.IsOpen ? 0.85f : 0f, Time.deltaTime * 4f);
            if (!Panel.IsOpen && near && Time.frameCount != Panel.ClosedFrame && InteractInput.Pressed())
            {
                string who = PlayerDye != null && PlayerDye.Animator != null && PlayerDye.Animator.Art != null ? PlayerDye.Animator.Art.CharacterId : "ishia";
                Panel.transform.position = new Vector3(Body.Position.x + 2.6f, Body.Position.y + 1.6f, 0);
                Panel.Open(who, PlayerDye);
            }
            PlayerInput2D.Blocked = Panel.IsOpen;
        }

        void OnDisable() { PlayerInput2D.Blocked = false; }
    }
}
