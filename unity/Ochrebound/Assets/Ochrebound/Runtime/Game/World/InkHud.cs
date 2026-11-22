using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Inkmarks held, set in the corner like a page number. After a change it says "kept" for a moment once the
    /// save is in lasting storage (on the web: once IndexedDB has it, so a reload from then on keeps the count), and it
    /// says plainly when the save could not be kept (OB-02). Updates only when something changes.</summary>
    public sealed class InkHud : MonoBehaviour
    {
        public TextMeshPro Text;
        public TextMeshPro Status;   // a line under the slip: "kept", or why the save was not kept
        public SpriteRenderer StatusSlip;
        int last = -1, seenChanges, confirmFor = -1;
        float keptUntil;
        string shown;
        public SpriteRenderer Slip;          // the corner slip; the whole corner waits for the handback (OB-13)
        float shownA = -1f;

        void LateUpdate()
        {
            if (Text == null) return;
            float want = Ochrebound.Game.Cinema.CinematicDirector.AnyPlaying ? 0f : 1f;
            float a = shownA < 0f ? want : Mathf.MoveTowards(shownA, want, Time.unscaledDeltaTime * 1.6f);
            if (!Mathf.Approximately(a, shownA))
            {
                shownA = a; Text.alpha = a;
                if (Slip != null) Slip.color = new Color(1, 1, 1, 0.92f * a);
            }
            var ps = ProgressService.Instance;
            int n = ps.State.Inkmarks;
            if (ps.Changes != seenChanges) { seenChanges = ps.Changes; confirmFor = seenChanges; }
            if (confirmFor >= 0 && ps.Kept) { keptUntil = Time.unscaledTime + 1.6f; confirmFor = -1; }
            string problem = ps.SaveProblem;
            string status = problem ?? (Time.unscaledTime < keptUntil ? "kept" : "");
            string s = $"Inkmarks  {n}";
            if (s + status == shown) return;
            shown = s + status; last = n;
            Text.text = s;
            if (Status != null)
            {
                Status.text = status; Status.gameObject.SetActive(status.Length > 0);
                if (StatusSlip != null)
                {
                    StatusSlip.gameObject.SetActive(status.Length > 0);
                    if (status.Length > 0) { Status.ForceMeshUpdate(); float w = Mathf.Max(0.7f, Status.preferredWidth + 0.24f);
                        var ls = StatusSlip.transform.localScale; StatusSlip.transform.localScale = new Vector3(w / Mathf.Max(0.01f, StatusSlip.sprite.bounds.size.x), ls.y, 1f); }
                }
            }
        }
    }
}
