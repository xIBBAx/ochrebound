using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Something worth a look. Near it, a small "look" mark inks in; interact, and the character's own
    /// line (Ishia and Kai notice different things) appears on a paper slip above it for a few seconds.</summary>
    public sealed class InspectPoint : MonoBehaviour
    {
        public string Id;
        public float Radius = 1.2f;
        public PlatformerController Body;
        public TextMeshPro Prompt, Line, Footnote;   // Footnote: the independence note on the Pillars
        public SpriteRenderer PromptSlip;             // the paper tab under "look": legible over any painting
        public SpriteRenderer Slip;
        float shown = -10f, promptA;

        public const string IndependenceNote = "An independent personal project; not affiliated with Anthropic, OpenAI or Anomaly. Logos belong to their owners.";
        bool IsPillar => Id != null && (Id.EndsWith("_door") || Id.EndsWith("_shutter"));
        /// <summary>The line on screen now belongs to this point (tests and the type audit).</summary>
        public bool Reading => StoryLane.Instance != null ? StoryLane.Instance.Showing(this) : Time.time - shown < 4f;

        public static string LineFor(string id, string who)   // public: the type audit fits every line to its slip
        {
            bool k = who == "kai";
            switch (id)
            {
                case "notice_board": return k ? "Stamped UNCHECKED. Perfect lines, no thumbprint: Copyhouse paper." : "Stamped UNCHECKED, and no print anywhere. Too clean to be real.";
                case "bridge_post": return k ? "Checked twice. Somebody didn't trust the first time." : "Two prints. One's tiny. Somebody brought a helper.";
                case "hesper_ticks": return k ? "One tick per plank. She's tested every one." : "She listens to the wood. I want to learn that.";
                case "comma": return k ? "She has excellent taste in paperwork." : "She's on the bridge plans again.";
                case "lintel": return k ? "Everyone says it. Nobody says what it costs." : "Mum used to say it every time she pressed a print.";
                case "claude_door": return k ? "Tuned. The others aren't. Why this one first?" : "It's warm. Something in there is waiting.";
                case "chalk_slot": return k ? "Measured, not built. A metre between every tick." : "Someone's already drawn the door. Now it needs a builder.";
                case "codex_shutter":
                case "opencode_shutter": return k ? "Untuned. Whatever opens these, we don't have it yet." : "Locked. I hate locked.";
            }
            return "";
        }

        void Update()
        {
            if (Body == null) return;
            float d = Vector2.Distance(Body.Position, transform.position);
            bool near = d < Radius;
            promptA = Mathf.MoveTowards(promptA, near && Time.time - shown > 3.8f ? 1f : 0f, Time.deltaTime * 4f);
            if (Prompt != null) Prompt.color = new Color(Prompt.color.r, Prompt.color.g, Prompt.color.b, promptA);
            if (PromptSlip != null) PromptSlip.color = new Color(1, 1, 1, promptA);
            if (near && InteractInput.Pressed())
            {
                shown = Time.time;
                string line = LineFor(Id, ProgressService.Instance.State.Character);
                if (StoryLane.Instance != null)
                {
                    // the line is read in the one story lane on screen (never over the face, never off the frame)
                    StoryLane.Instance.Show(this, line, Footnote != null || IsPillar ? IndependenceNote : null);
                    return;
                }
                if (Line != null) Line.text = line;
            }
            if (StoryLane.Instance != null) return;
            float t = Time.time - shown;
            float a = t < 0.25f ? t / 0.25f : t < 3.6f ? 1f : Mathf.Max(0f, 1f - (t - 3.6f) / 0.4f);
            if (Line != null) Line.color = new Color(Line.color.r, Line.color.g, Line.color.b, a);
            if (Slip != null) Slip.color = new Color(1, 1, 1, a * 0.95f);
            if (Footnote != null) Footnote.color = new Color(Footnote.color.r, Footnote.color.g, Footnote.color.b, a);
        }
    }
}
