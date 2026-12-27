using System.Collections.Generic;
using Ochrebound.Game.Rendering;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// Where the High Parapet ends. Up there the street below is put away under the terrace's own painting, as wide as the
    /// street camera ever sees. The wide view sees further: past the painting's right-hand edge, to the houses by the gate.
    /// So the terrace ends as terraces do, at a gate pier (the bridge's own masonry, tools/art/menuworld/world.py), and
    /// behind the pier runs the garden wall of the street's last stretch with everything that belongs to it: the same plate,
    /// from the pier on, and the same things before it, at the height they really have. None of it is ever in the street
    /// camera's own frame, so nothing appears when the turn begins.
    ///
    /// The town below the terrace is one plate, and where the great bridge's piers stood in the picture the plate has holes with straight
    /// sides, as wide as a pier. From the street camera a pier fills each. Turned, the piers have moved on. So as the look leaves, the town
    /// goes on across them (Resources/Atmosphere/terrace_town, painted for this: tools/art/menuworld/terracetown.py; its pivot is the plate's).
    /// </summary>
    sealed class TerraceEnd
    {
        /// <summary>The pier's middle (m along the street): the wall's plate begins behind it.</summary>
        public const float Pier = 52.3f;
        const int SheetOrder = 38;                              // the ball on the pier: after the street, before the quay
        Transform street; ParallaxLayer plane; SpriteRenderer wall, ball, town, terrace; readonly List<Renderer> lent = new List<Renderer>(32), all = new List<Renderer>(256); Vector3 was; bool standing, moved;
        public bool Standing => standing;

        /// <summary>Lift-off (<paramref name="on"/>) and landing. Off the parapet there is nothing to do.</summary>
        public void Stand(bool on, Sprite finial, Transform home)
        {
            on &= VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet;
            if (on == standing) return;
            if (on && !Find()) return;
            standing = on;
            if (on)
            {
                street.GetComponentsInChildren(true, all); lent.Clear();
                foreach (var r in all) if (r != wall && r.enabled && (r.bounds.min.x > Pier || r.bounds.center.x > Pier && r.name.StartsWith(BridgeDepth.PassageName))) lent.Add(r);      // (the ground under the first arch reaches back behind the pier)
                all.Clear();
                if (ball == null && finial != null)
                {
                    ball = new GameObject("The ball on the terrace's gate pier").AddComponent<SpriteRenderer>(); ball.transform.SetParent(home, false);
                    ball.sprite = finial; ball.sharedMaterial = wall.sharedMaterial; ball.sortingLayerID = wall.sortingLayerID; ball.sortingOrder = SheetOrder;
                }
            }
            wall.enabled = on; RenderHolds.Lend(wall, on); if (ball != null) ball.enabled = on;
            if (on && town == null) Town(); if (town != null) town.enabled = false;
            foreach (var r in lent) if (r != null) RenderHolds.Lend(r, on);
        }

        void Town()
        {
            var zone = VistaOverlookZone.Instance; var s = Resources.Load<Sprite>("Atmosphere/terrace_town"); if (s == null || zone == null || zone.Parapet == null) return;
            foreach (var r in zone.Parapet.GetComponentsInChildren<SpriteRenderer>(true)) if (r.sprite != null && (terrace == null || r.bounds.size.x > terrace.bounds.size.x)) terrace = r;
            if (terrace == null) return;
            town = new GameObject("The town behind the piers").AddComponent<SpriteRenderer>(); var t = town.transform; t.SetParent(terrace.transform, false); t.localPosition = Vector3.zero;
            town.sprite = s; town.sharedMaterial = terrace.sharedMaterial; town.sortingLayerID = terrace.sortingLayerID; town.sortingOrder = terrace.sortingOrder + 1; town.enabled = false;
            // (its own block: the plate's, copied, brings the plate's picture with it, and the card draws that one)
            var block = new MaterialPropertyBlock(); block.SetFloat("_MipBiasGL", s.texture.mipMapBias); town.SetPropertyBlock(block);
        }

        /// <summary>For the one frame that is drawn wide: the plane as high as the street is. <see cref="PutBack"/> undoes it. away: how far the look has left home, 0..1.</summary>
        public void Place(Vector3 eye, Vector3 top, float away)
        {
            if (standing && town != null)
            {
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.22f, away)); Color c = terrace.color; c.a *= a; town.color = c; bool seen = a > 0.004f && RenderHolds.Drawn(terrace); if (town.enabled != seen) town.enabled = seen;
            }
            if (!standing || moved || street == null) return;
            was = street.position; street.position = was + Vector3.up * plane.VistaDrop; moved = true;
            // a ball looks the same from every side: its one drawing faces whoever looks
            if (ball != null) ball.transform.SetPositionAndRotation(top, Quaternion.Euler(0f, Mathf.Atan2(top.x - eye.x, top.z - eye.z) * Mathf.Rad2Deg, 0f));
        }

        public void PutBack() { if (moved && street != null) street.position = was; moved = false; }

        bool Find()
        {
            if (wall != null) return true;
            var host = GameObject.Find("Plane L4"); if (host == null) return false;
            street = host.transform; plane = host.GetComponent<ParallaxLayer>(); if (plane == null) return false;
            SpriteRenderer last = null;
            foreach (var r in street.GetComponentsInChildren<SpriteRenderer>(true)) if (r.sprite != null && r.name.StartsWith("L4") && r.bounds.min.x < Pier && r.bounds.max.x > Pier && (last == null || r.sortingOrder > last.sortingOrder)) last = r;
            if (last == null) return false;
            // the same plate from the pier on: the same picture, the same normals, nothing copied
            Sprite s = last.sprite; float ppu = s.pixelsPerUnit; Rect all_ = s.rect; float cut = Mathf.Round((Pier - last.transform.position.x) * ppu + s.pivot.x), wide = all_.width - cut;
            if (cut <= 0f || wide < 16f) return false;
            var others = new SecondarySpriteTexture[s.GetSecondaryTextureCount()]; s.GetSecondaryTextures(others);
            var part = Sprite.Create(s.texture, new Rect(all_.x + cut, all_.y, wide, all_.height), new Vector2((s.pivot.x - cut) / wide, s.pivot.y / all_.height), ppu, 0, SpriteMeshType.FullRect, Vector4.zero, false, others); part.name = s.name + " past the terrace"; part.hideFlags = HideFlags.DontSave;
            wall = new GameObject("L4 past the terrace").AddComponent<SpriteRenderer>(); wall.transform.SetParent(last.transform.parent, false); wall.transform.localPosition = last.transform.localPosition; wall.transform.localScale = last.transform.localScale;
            wall.sprite = part; wall.sharedMaterial = last.sharedMaterial; wall.color = last.color; wall.sortingLayerID = last.sortingLayerID; wall.sortingOrder = last.sortingOrder;
            var block = new MaterialPropertyBlock(); last.GetPropertyBlock(block); block.SetTexture("_MainTex", s.texture); wall.SetPropertyBlock(block); wall.enabled = false;
            return true;
        }

        public void Dispose()
        {
            PutBack(); if (standing) Stand(false, null, null);
            if (wall != null) { if (wall.sprite != null) Object.Destroy(wall.sprite); Object.Destroy(wall.gameObject); }
            if (ball != null) Object.Destroy(ball.gameObject); if (town != null) Object.Destroy(town.gameObject);
        }
    }
}
