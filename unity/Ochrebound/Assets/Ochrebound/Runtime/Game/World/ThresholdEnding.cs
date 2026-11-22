using Ochrebound.Core.Cinema;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Where the written story stops for now: the Claude Code Pillar's door, the one the Sahars finished. Interact at
    /// it and the two leaves swing in on their outer hinges, warm light fills the doorway (nothing inside is ever
    /// drawn), the frame holds, and the game fades to a card: the path inside is not written yet. From the card: back
    /// to the title, watch the opening again, or keep walking the Margin (the door closes; the traveller stands a few
    /// steps back, every Inkmark kept). Reaching the door is remembered (ochre.threshold_reached).
    /// </summary>
    public sealed class ThresholdEnding : MonoBehaviour
    {
        public PlatformerController Body;
        public Transform LeafL, LeafR;                 // pivots on their outer edges (the hinges)
        public SpriteRenderer LightL, LightR;          // the doorway's light, behind each leaf
        public Light2D DoorLight;
        public float Radius = 1.4f;
        public Vector2 ResumeAt;                       // a safe place a few steps back from the door
        public TMP_FontAsset Display, Text;
        public string TitleScene = "CharacterSelect";
        public const string PrefKey = "ochre.threshold_reached";
        public const float OpenAt = 0.5f, OpenFor = 1.8f, HoldUntil = 3.6f, FadeFor = 0.9f;

        public bool Opening { get; private set; }
        public bool CardShown { get; private set; }
        public int Selected { get; private set; }
        public static readonly string[] Options = { "Return to the title", "Watch the opening again", "Keep walking the Margin" };
        public bool TestInteract;                      // PlayMode tests press Interact without a device
        float t, baseLight; Vector3 scaleL, scaleR;
        Canvas card; Image veil; TextMeshProUGUI heading, line; readonly TextMeshProUGUI[] items = new TextMeshProUGUI[3];

        void Start()
        {
            if (LeafL != null) scaleL = LeafL.localScale;
            if (LeafR != null) scaleR = LeafR.localScale;
            if (DoorLight != null) baseLight = DoorLight.intensity;
            SetLight(0f);
        }

        void SetLight(float a)
        {
            foreach (var l in new[] { LightL, LightR }) if (l != null) l.color = new Color(1, 1, 1, a);
        }

        void Update()
        {
            if (Body == null) return;
            if (!Opening)
            {
                bool near = Vector2.Distance(Body.Position, transform.position) < Radius;
                if (near && (TestInteract || InteractInput.Pressed())) Begin();
                TestInteract = false;
                return;
            }
            if (CardShown) { CardInput(); return; }
            t += Time.deltaTime;
            float o = Ease((t - OpenAt) / OpenFor);
            if (LeafL != null) LeafL.localScale = new Vector3(scaleL.x * (1f - 0.9f * o), scaleL.y, scaleL.z);
            if (LeafR != null) LeafR.localScale = new Vector3(scaleR.x * (1f - 0.9f * o), scaleR.y, scaleR.z);
            SetLight(o);
            if (DoorLight != null) DoorLight.intensity = Mathf.Lerp(baseLight, baseLight * 2.6f, o);
            if (t >= HoldUntil)
            {
                EnsureCard();
                float f = Ease((t - HoldUntil) / FadeFor);
                veil.color = new Color(0.06f, 0.05f, 0.04f, f);
                if (f >= 1f) ShowCard(true);
            }
        }

        static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        void Begin()
        {
            Opening = true; t = 0f;
            PlayerInput2D.Lock(this);
            PlayerPrefs.SetInt(PrefKey, 1); PlayerPrefs.Save(); WebSync.Sync();
        }

        void EnsureCard()
        {
            if (card != null) return;
            var go = new GameObject("Threshold card", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            card = go.GetComponent<Canvas>(); card.renderMode = RenderMode.ScreenSpaceOverlay; card.sortingOrder = 31000;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            veil = new GameObject("Veil", typeof(Image)).GetComponent<Image>(); veil.transform.SetParent(go.transform, false);
            var vr = veil.rectTransform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;
            veil.color = new Color(0.06f, 0.05f, 0.04f, 0f);
            heading = Label("The door is open", Display, 64, new Vector2(0, 150));
            line = Label("The path inside is not written yet.", Text, 36, new Vector2(0, 70));
            for (int i = 0; i < items.Length; i++) items[i] = Label(Options[i], Text, 34, new Vector2(0, -40 - i * 64));
            ShowCard(false);
        }

        TextMeshProUGUI Label(string s, TMP_FontAsset font, float size, Vector2 pos)
        {
            var l = new GameObject(s, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            l.transform.SetParent(card.transform, false);
            if (font != null) l.font = font;
            l.text = s; l.fontSize = size; l.alignment = TextAlignmentOptions.Center; l.color = new Color(0.95f, 0.91f, 0.84f, 1f);
            var r = l.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(1400, size * 1.6f); r.anchoredPosition = pos;
            return l;
        }

        void ShowCard(bool on)
        {
            CardShown = on;
            heading.gameObject.SetActive(on); line.gameObject.SetActive(on);
            foreach (var i in items) i.gameObject.SetActive(on);
            if (on) Paint();
        }

        void Paint()
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i].fontStyle = i == Selected ? FontStyles.Bold : FontStyles.Normal;
                items[i].color = i == Selected ? new Color(0.98f, 0.86f, 0.62f, 1f) : new Color(0.85f, 0.81f, 0.74f, 0.85f);
                items[i].text = (i == Selected ? "›  " : "") + Options[i];
            }
        }

        void CardInput()
        {
            var k = Keyboard.current; var g = Gamepad.current;
            int d = 0; bool ok = false;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) d = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) d = 1;
                ok |= k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame;
            }
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame || g.leftStick.up.wasPressedThisFrame) d = -1;
                if (g.dpad.down.wasPressedThisFrame || g.leftStick.down.wasPressedThisFrame) d = 1;
                ok |= g.buttonSouth.wasPressedThisFrame;
            }
            var mouse = Mouse.current;
            if (mouse != null)
                for (int i = 0; i < items.Length; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(items[i].rectTransform, mouse.position.ReadValue()))
                    {
                        if (Selected != i) { Selected = i; Paint(); }
                        if (mouse.leftButton.wasPressedThisFrame) ok = true;
                    }
            if (d != 0) { Selected = (Selected + d + items.Length) % items.Length; Paint(); }
            if (ok) Choose(Selected);
        }

        /// <summary>0 = title, 1 = the opening again (then back to this card), 2 = keep walking (the door closes).</summary>
        public void Choose(int i)
        {
            Selected = i;
            if (i == 0) { PlayerInput2D.Unlock(this); SceneManager.LoadScene(TitleScene); return; }
            if (i == 1) { ShowCard(false); Ochrebound.Game.Cinema.FilmPlayer.Play(Films.Opening, _ => ShowCard(true)); return; }
            // keep walking: the door closes again, the traveller a few steps back, nothing past the threshold
            ShowCard(false); veil.color = new Color(0, 0, 0, 0);
            if (LeafL != null) LeafL.localScale = scaleL;
            if (LeafR != null) LeafR.localScale = scaleR;
            SetLight(0f); if (DoorLight != null) DoorLight.intensity = baseLight;
            Body.Teleport(ResumeAt);
            Opening = false; t = 0f;
            PlayerInput2D.Unlock(this, 0.25f);
        }

        void OnDestroy() { PlayerInput2D.Unlock(this); }
    }
}
