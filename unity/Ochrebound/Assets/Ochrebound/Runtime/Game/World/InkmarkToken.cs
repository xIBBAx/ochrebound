using Ochrebound.Core.Progress;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A stamped ink token (one-time practice source). Touch it and it is claimed into the ledger;
    /// a claimed token never comes back, even after reloading.</summary>
    public sealed class InkmarkToken : MonoBehaviour
    {
        public string ClaimId;
        public PlatformerController Body;
        Vector3 rest; float phase; bool taken; float fade = 1f;
        SpriteRenderer sr;

        void Start()
        {
            rest = transform.position; phase = (ClaimId.GetHashCode() & 255) / 40f;
            sr = GetComponent<SpriteRenderer>();
            if (ProgressService.Instance.State.Claims.Contains(ClaimId)) gameObject.SetActive(false);
        }

        void Update()
        {
            if (taken)
            {
                fade -= Time.deltaTime * 3f;
                transform.position += Vector3.up * Time.deltaTime * 0.8f;
                if (sr != null) sr.color = new Color(1, 1, 1, Mathf.Max(0, fade));
                if (fade <= 0) gameObject.SetActive(false);
                return;
            }
            transform.position = rest + new Vector3(0, Mathf.Sin(Time.time * 1.6f + phase) * 0.05f, 0);
            if (Body != null && Vector2.Distance(Body.Position + new Vector2(0, 0.7f), transform.position) < 0.6f)
            {
                taken = ProgressService.Instance.Record(new LedgerEvent(EventKind.InkmarkClaimed, ClaimId));
                if (!taken) gameObject.SetActive(false);
            }
        }
    }
}
