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
        public SpriteRenderer PromptSlip;

        void Update()
        {
            if (Body == null || Panel == null) return;
            bool near = Vector2.Distance(Body.Position, transform.position) < Radius;
            if (Prompt != null) Prompt.alpha = Mathf.MoveTowards(Prompt.alpha, near && !Panel.IsOpen ? 1f : 0f, Time.deltaTime * 4f);
            if (PromptSlip != null && Prompt != null) PromptSlip.color = new Color(1, 1, 1, Prompt.alpha);
            if (!Panel.IsOpen && near && Time.frameCount != Panel.ClosedFrame && !PlayerInput2D.Blocked && InteractInput.Pressed())
            {
                string who = PlayerDye != null && PlayerDye.Animator != null && PlayerDye.Animator.Art != null ? PlayerDye.Animator.Art.CharacterId : "ishia";
                var cam = Camera.main;
                Vector3 c = cam != null ? cam.transform.position : (Vector3)Body.Position;
                float side = Body.Position.x <= c.x ? 1f : -1f;          // the half of the view the player is not in
                Panel.transform.position = new Vector3(c.x + side * 2.3f, c.y + 0.25f, 0);
                Panel.Open(who, PlayerDye);
            }
            if (Panel.IsOpen) PlayerInput2D.Lock(this); else PlayerInput2D.Unlock(this);
        }

        void OnDisable() { PlayerInput2D.Unlock(this); }
    }
}
