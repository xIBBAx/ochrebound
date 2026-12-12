using Ochrebound.Core.Settings;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// PAINTER'S FRAME / VIEWFINDER MODE (Dec 2026): lift a hand-inked framing glass over the Ochre Basin (V on the street
    /// or Pause -> Frame a Postcard). Zero HUD boxes or widgets: four tapered iron-gall corner registration marks (Ink.Hairline),
    /// optional faint rule-of-thirds ink lines (G), smooth pan (WASD / Arrows / left stick) & detail zoom (Q / E / scroll,
    /// strictly inside 0.74x..1.0x painted bounds so zero void ever shows), world freeze (Space), live Hour of Day shift (H),
    /// clean overlay toggle (F / Tab), and full-bleed Postcard capture (P / Enter — ScreenSpaceOverlay canvas never enters
    /// Camera.main.Render).
    /// Runs at execution order 110 (between CinemachineBrain at 100 and ParallaxLayer at 120), so panning & zooming drives
    /// authentic 2.5D parallax even while world time is frozen.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public sealed class ViewfinderMode : MonoBehaviour
    {
        public static ViewfinderMode Instance { get; private set; }
        public static bool Active => Instance != null && Instance.active;
        public static bool Frozen => Instance != null && Instance.active && Instance.worldFrozen;

        bool active, worldFrozen, guidesOn, frameHidden, marginStamp;
        int openFrame = -1;
        float zoom = 1f, targetZoom = 1f;
        Vector2 focus, targetFocus;
        float uiAlpha, guidesAlpha, stampAlpha, shutterAlpha;

        Canvas canvas;
        CanvasScaler scaler;
        CanvasGroup rootGroup, guidesGroup, stampGroup;
        RawImage shutterImg, footerWash;
        TextMeshProUGUI footerText, stampPreviewText;
        readonly RawImage[] corners = new RawImage[8];
        readonly RawImage[] cornerHalos = new RawImage[8];
        string lastFooter;

        const float MinZoom = 0.74f, MaxZoom = 1f;
        const float PanSpeed = 6.2f, ZoomSpeed = 0.42f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded -= OnScene; SceneManager.sceneLoaded += OnScene; Join(SceneManager.GetActiveScene()); }
        static void OnScene(Scene s, LoadSceneMode m) => Join(s);
        static void Join(Scene s)
        {
            if (s.name != MenuRoot.StreetScene || Instance != null || LaunchArgs.Automated) return;
            var go = new GameObject("Viewfinder mode");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<ViewfinderMode>();
        }

        void Awake()
        {
            Instance = this;
            BuildOverlay();
            SettingsService.Changed += OnSettingsDomains;
            ApplyScale();
        }

        void OnDestroy()
        {
            SettingsService.Changed -= OnSettingsDomains;
            if (active) CloseImmediate();
            WorldTime.Hold(this, false);
            if (Instance == this) Instance = null;
        }

        /// <summary>Settings changed: acts only when its own domains did (the interface size or custom key bindings).</summary>
        void OnSettingsDomains(Ochrebound.Core.Settings.SettingsDomain d)
        {
            if ((d & Ochrebound.Core.Settings.SettingsDomain.Hud) != 0) ApplyScale();
            if ((d & (Ochrebound.Core.Settings.SettingsDomain.Hud | Ochrebound.Core.Settings.SettingsDomain.Controls | Ochrebound.Core.Settings.SettingsDomain.World)) != 0 && active) RefreshFooter();
        }

        void OnSettingsChanged()
        {
            ApplyScale();
            if (active) RefreshFooter();
        }

        void ApplyScale()
        {
            if (scaler == null) return;
            float k = Mathf.Clamp(SettingsService.Current != null ? SettingsService.Current.UiScale : 1f, 0.9f, 1.3f);
            scaler.referenceResolution = new Vector2(1920f / k, 1080f / k);
        }

        void BuildOverlay()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 430;   // below MenuRoot (1000) and Postcard note (450), above PlaceLedger (400)
            canvas.enabled = false;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            var cRt = (RectTransform)transform;
            var root = MenuUi.Stretch(MenuUi.Rect("Viewfinder", cRt));
            rootGroup = root.gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f; rootGroup.interactable = false; rootGroup.blocksRaycasts = false;

            // Optional whisper-faint rule-of-thirds ink guides (off by default; toggle with G)
            var guidesRt = MenuUi.Stretch(MenuUi.Rect("Guides", root));
            guidesGroup = guidesRt.gameObject.AddComponent<CanvasGroup>();
            guidesGroup.alpha = 0f; guidesGroup.interactable = false; guidesGroup.blocksRaycasts = false;
            AddGuide(guidesRt, "Third V1", new Vector2(1f / 3f, 0.06f), new Vector2(1f / 3f, 0.94f), new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f));
            AddGuide(guidesRt, "Third V2", new Vector2(2f / 3f, 0.06f), new Vector2(2f / 3f, 0.94f), new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f));
            AddGuide(guidesRt, "Third H1", new Vector2(0.05f, 1f / 3f), new Vector2(0.95f, 1f / 3f), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f));
            AddGuide(guidesRt, "Third H2", new Vector2(0.05f, 2f / 3f), new Vector2(0.95f, 2f / 3f), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f));

            // Four hand-inked corner registration brackets (tapered Ink.Hairline strokes with feathered parchment backing)
            const float InsetX = 56f, InsetY = 48f, Arm = 54f, Thick = 5.5f;
            int ci = 0;
            void Corner(Vector2 anchor, Vector2 pos, float rotH, float rotV, Vector2 dirH, Vector2 dirV)
            {
                MakeArm(root, ci++, anchor, pos + dirH * (Arm * 0.5f), new Vector2(Arm, Thick), rotH);
                MakeArm(root, ci++, anchor, pos + dirV * (Arm * 0.5f), new Vector2(Arm, Thick), rotV);
            }
            Corner(new Vector2(0f, 1f), new Vector2(InsetX, -InsetY), 0f, -90f, Vector2.right, Vector2.down);
            Corner(new Vector2(1f, 1f), new Vector2(-InsetX, -InsetY), 180f, -90f, Vector2.left, Vector2.down);
            Corner(new Vector2(0f, 0f), new Vector2(InsetX, InsetY), 0f, 90f, Vector2.right, Vector2.up);
            Corner(new Vector2(1f, 0f), new Vector2(-InsetX, InsetY), 180f, 90f, Vector2.left, Vector2.up);

            // Quiet bottom margin whisper (feathered vellum wash + deep iron-gall Cormorant italic; zero box)
            footerWash = MenuUi.Raw(root, "Margin wash", Ink.Radial(), Ink.A(Ink.Parchment, 0.88f));
            var fw = (RectTransform)footerWash.transform;
            fw.anchorMin = fw.anchorMax = new Vector2(0.5f, 0f); fw.pivot = new Vector2(0.5f, 0.5f);
            fw.anchoredPosition = new Vector2(0f, 44f); fw.sizeDelta = new Vector2(1320f, 78f);

            var style = MenuStyle.Load();
            footerText = MenuUi.Text(root, "Margin hint", style != null ? style.SerifItalic : null, TypeRole.Secondary, Ink.A(PlaceLedger.IronGallDeep, 0.94f), TextAlignmentOptions.Center);
            var ft = (RectTransform)footerText.transform;
            ft.anchorMin = ft.anchorMax = new Vector2(0.5f, 0f); ft.pivot = new Vector2(0.5f, 0.5f);
            ft.anchoredPosition = new Vector2(0f, 44f); ft.sizeDelta = new Vector2(1480f, 34f);

            // Warm parchment shutter breath (never blinding white flash)
            shutterImg = MenuUi.Raw(cRt, "Shutter", Texture2D.whiteTexture, Ink.A(Ink.Parchment, 0f));
            MenuUi.Stretch((RectTransform)shutterImg.transform);

            // Live museum-grade parchment margin preview (toggled cleanly with M; baked onto saved PNG when active)
            var stampRt = MenuUi.Stretch(MenuUi.Rect("Margin stamp preview", root));
            stampGroup = stampRt.gameObject.AddComponent<CanvasGroup>();
            stampGroup.alpha = 0f; stampGroup.interactable = false; stampGroup.blocksRaycasts = false;
            var matCol = Ink.A(Ink.Parchment, 0.96f);
            void MatBar(string n, Vector2 amin, Vector2 amax)
            {
                var r = (RectTransform)MenuUi.Raw(stampRt, n, Texture2D.whiteTexture, matCol).transform;
                r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = r.offsetMax = Vector2.zero;
            }
            MatBar("Mat top", new Vector2(0f, 0.956f), new Vector2(1f, 1f));
            MatBar("Mat bottom", new Vector2(0f, 0f), new Vector2(1f, 0.118f));
            MatBar("Mat left", new Vector2(0f, 0.118f), new Vector2(0.036f, 0.956f));
            MatBar("Mat right", new Vector2(0.964f, 0.118f), new Vector2(1f, 0.956f));
            // Delicate iron-gall hairline border framing the opening
            void FrameLine(string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
            {
                var r = (RectTransform)MenuUi.Raw(stampRt, n, Texture2D.whiteTexture, Ink.A(PlaceLedger.IronGallDeep, 0.50f)).transform;
                r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
            }
            FrameLine("Rule top", new Vector2(0.036f, 0.956f), new Vector2(0.964f, 0.956f), new Vector2(-2f, 0f), new Vector2(2f, 1.5f));
            FrameLine("Rule bottom", new Vector2(0.036f, 0.118f), new Vector2(0.964f, 0.118f), new Vector2(-2f, -1.5f), new Vector2(2f, 0f));
            FrameLine("Rule left", new Vector2(0.036f, 0.118f), new Vector2(0.036f, 0.956f), new Vector2(-1.5f, -1.5f), new Vector2(0f, 1.5f));
            FrameLine("Rule right", new Vector2(0.964f, 0.118f), new Vector2(0.964f, 0.956f), new Vector2(0f, -1.5f), new Vector2(1.5f, 1.5f));
            stampPreviewText = MenuUi.Text(stampRt, "Stamp caption", style != null ? style.SerifItalic : null, TypeRole.Body, Ink.A(PlaceLedger.IronGallDeep, 0.88f), TextAlignmentOptions.MidlineLeft);
            var st = (RectTransform)stampPreviewText.transform;
            st.anchorMin = st.anchorMax = new Vector2(0.036f, 0.076f); st.pivot = new Vector2(0f, 0.5f);
            st.anchoredPosition = Vector2.zero; st.sizeDelta = new Vector2(960f, 36f);
            // Place parchment mat UNDER the margin hint text so the quiet controls footer stays crisp over the bottom mat edge
            stampRt.SetSiblingIndex(guidesRt.GetSiblingIndex() + 1);
        }

        void AddGuide(RectTransform parent, string name, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            var r = (RectTransform)MenuUi.Raw(parent, name, Texture2D.whiteTexture, Ink.A(PlaceLedger.IronGallDeep, 0.24f)).transform;
            r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
        }

        void MakeArm(RectTransform parent, int idx, Vector2 anchor, Vector2 pos, Vector2 size, float angle)
        {
            var halo = MenuUi.Raw(parent, "Corner halo " + idx, Ink.Hairline(), Ink.A(Ink.Parchment, 0.62f));
            var hr = (RectTransform)halo.transform;
            hr.anchorMin = hr.anchorMax = anchor; hr.pivot = new Vector2(0.5f, 0.5f);
            hr.anchoredPosition = pos; hr.sizeDelta = new Vector2(size.x + 6f, size.y + 4f);
            hr.localRotation = Quaternion.Euler(0f, 0f, angle);
            cornerHalos[idx] = halo;

            var line = MenuUi.Raw(parent, "Corner ink " + idx, Ink.Hairline(), Ink.A(PlaceLedger.IronGallDeep, 0.84f));
            var lr = (RectTransform)line.transform;
            lr.anchorMin = lr.anchorMax = anchor; lr.pivot = new Vector2(0.5f, 0.5f);
            lr.anchoredPosition = pos; lr.sizeDelta = size;
            lr.localRotation = Quaternion.Euler(0f, 0f, angle);
            corners[idx] = line;
        }

        /// <summary>Open Painter's Frame / Viewfinder mode over the current street or High Parapet view.</summary>
        public static void Open()
        {
            if (Instance == null) return;
            Instance.OpenInternal();
        }

        /// <summary>Close Viewfinder mode cleanly and return control to the street.</summary>
        public static void Close()
        {
            if (Instance == null) return;
            Instance.CloseImmediate();
        }

        void OpenInternal()
        {
            if (active || MenuRoot.Blocking) return;
            var cam = Camera.main;
            if (cam == null) return;
            active = true;
            openFrame = Time.frameCount;
            worldFrozen = false;
            frameHidden = false;
            zoom = targetZoom = 1f;
            focus = targetFocus = new Vector2(cam.transform.position.x, cam.transform.position.y);
            StreetFraming.ClampViewfinder(ref focus, StreetFraming.LastBaseOrtho, zoom, cam.aspect);
            targetFocus = focus;
            StreetFraming.ViewfinderActive = true;
            StreetFraming.ViewfinderZoom = zoom;
            StreetFraming.ViewfinderFocus = focus;
            PlayerInput2D.Lock(this);
            RefreshFooter();
            canvas.enabled = true;
            Debug.Log($"[Ochrebound] viewfinder: opened at x {focus.x:0.0} m");
        }

        void CloseImmediate()
        {
            if (!active) return;
            active = false;
            if (worldFrozen)
            {
                worldFrozen = false;
                WorldTime.Hold(this, false);                                  // its own hold only: a page's freeze is the page's
            }
            StreetFraming.ViewfinderActive = false;
            StreetFraming.ViewfinderZoom = 1f;
            var cam = Camera.main;
            if (cam != null && cam.orthographic && StreetFraming.LastBaseOrtho > 0.1f)
                cam.orthographicSize = StreetFraming.LastBaseOrtho;
            PlayerInput2D.Unlock(this, 0.2f);
            Debug.Log("[Ochrebound] viewfinder: closed");
        }

        string StampCaption()
        {
            string place = PlaceLedger.NearestPlaceTitle(focus.x);
            string hour = SceneLighting.HourName(SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon);
            return $"{place}  \u00B7  {hour}";
        }

        void RefreshFooter()
        {
            string hour = SceneLighting.HourName(SettingsService.Current != null ? SettingsService.Current.SunHour : GameSettings.SunAfternoon);
            string timeWord = worldFrozen ? "Frozen" : "Freeze";
            string stampWord = marginStamp ? "Stamped" : "Margin";
            string jKey = GameControls.KeyShort("jump"), hKey = GameControls.KeyShort("hour"), pKey = GameControls.KeyShort("postcard");
            string text = $"WASD Pan  \u00B7  Q / E Zoom  \u00B7  {jKey} {timeWord}  \u00B7  {hKey} {hour}  \u00B7  G Guides  \u00B7  M {stampWord}  \u00B7  {pKey} Keep  \u00B7  Esc Back";
            if (stampPreviewText != null) stampPreviewText.text = StampCaption();
            if (text == lastFooter) return;
            lastFooter = text;
            footerText.text = text;
            footerText.ForceMeshUpdate();
            if (footerWash != null)
            {
                float w = Mathf.Clamp(footerText.preferredWidth + 168f, 680f, 1820f);
                ((RectTransform)footerWash.transform).sizeDelta = new Vector2(w, 78f);
            }
        }

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (active && MenuRoot.Blocking) { CloseImmediate(); }

            if (active && Time.frameCount != openFrame)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                var pad = Gamepad.current;

                // Back (Esc, Backspace, the pad's East) closes the Viewfinder and nothing else on that key-down (Menu.UiInput);
                // the browser takes Esc to leave full screen, so Backspace and V close it too
                bool back = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) || (pad != null && pad.buttonEast.wasPressedThisFrame);
                bool exit = (back && UiInput.TakeBack())
                            || (GameControls.Viewfinder != null && GameControls.Viewfinder.WasPressedThisFrame());
                if (exit) { CloseImmediate(); return; }

                // Freeze / unfreeze world time cleanly (SceneLighting still shifts live while frozen!)
                if ((GameControls.Jump != null && GameControls.Jump.WasPressedThisFrame())
                    || (kb != null && kb.spaceKey.wasPressedThisFrame)
                    || (pad != null && pad.buttonWest.wasPressedThisFrame))
                {
                    worldFrozen = !worldFrozen;
                    WorldTime.Hold(this, worldFrozen);
                    RefreshFooter();
                }
                if (GameControls.Hour != null && GameControls.Hour.WasPressedThisFrame())
                {
                    StreetExpression.CycleSunHour();
                    RefreshFooter();
                }
                if (kb != null && kb.gKey.wasPressedThisFrame) guidesOn = !guidesOn;
                if (kb != null && kb.mKey.wasPressedThisFrame) { marginStamp = !marginStamp; RefreshFooter(); }
                if (kb != null && (kb.fKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) frameHidden = !frameHidden;

                if ((GameControls.Postcard != null && GameControls.Postcard.WasPressedThisFrame())
                    || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    || (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame)))
                {
                    shutterAlpha = 1f;
                    Postcard.KeepQuietly(marginStamp, marginStamp ? StampCaption() : null);
                }

                // Pan & Zoom inputs (frame-rate independent, strictly clamped inside painted world bounds)
                Vector2 pan = Vector2.zero;
                float zIn = 0f;
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) pan.x -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) pan.x += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) pan.y -= 1f;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) pan.y += 1f;
                    if (kb.eKey.isPressed || kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) zIn -= 1f;   // zoom in (smaller ortho)
                    if (kb.qKey.isPressed || kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) zIn += 1f;  // zoom out (toward 1.0)
                }
                if (mouse != null)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f) targetZoom = Mathf.Clamp(targetZoom - Mathf.Sign(scroll) * 0.045f, MinZoom, MaxZoom);
                }
                if (pad != null)
                {
                    Vector2 st = pad.leftStick.ReadValue();
                    if (st.sqrMagnitude > 0.04f) pan += st;
                    zIn += (pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue());
                }

                targetZoom = Mathf.Clamp(targetZoom + zIn * ZoomSpeed * udt, MinZoom, MaxZoom);
                targetFocus += pan * (PanSpeed * zoom * udt);
                var cam = Camera.main;
                float aspect = cam != null ? cam.aspect : (16f / 9f);
                StreetFraming.ClampViewfinder(ref targetFocus, StreetFraming.LastBaseOrtho, targetZoom, aspect);

                float smooth = 1f - Mathf.Exp(-udt * 10f);
                zoom = Mathf.Lerp(zoom, targetZoom, smooth);
                focus = Vector2.Lerp(focus, targetFocus, smooth);
                StreetFraming.ClampViewfinder(ref focus, StreetFraming.LastBaseOrtho, zoom, aspect);
                StreetFraming.ViewfinderZoom = zoom;
                StreetFraming.ViewfinderFocus = focus;
            }

            // Smooth overlay fades (canvas completely disabled when hidden)
            float targetUi = active && !frameHidden ? 1f : 0f;
            uiAlpha = Mathf.MoveTowards(uiAlpha, targetUi, udt / (targetUi > uiAlpha ? 0.28f : 0.20f));
            guidesAlpha = Mathf.MoveTowards(guidesAlpha, active && guidesOn && !frameHidden ? 1f : 0f, udt / 0.22f);
            stampAlpha = Mathf.MoveTowards(stampAlpha, active && marginStamp && !frameHidden ? 1f : 0f, udt / 0.24f);
            if (shutterAlpha > 0f) shutterAlpha = Mathf.MoveTowards(shutterAlpha, 0f, udt / 0.18f);

            bool anyVisible = uiAlpha > 0.001f || shutterAlpha > 0.001f;
            if (canvas.enabled != anyVisible) canvas.enabled = anyVisible;
            if (anyVisible)
            {
                rootGroup.alpha = MenuUi.Ease(uiAlpha);
                guidesGroup.alpha = MenuUi.Ease(guidesAlpha);
                if (stampGroup != null)
                {
                    stampGroup.alpha = MenuUi.Ease(stampAlpha);
                    if (marginStamp && stampPreviewText != null) stampPreviewText.text = StampCaption();
                }
                float cornerFade = 1f - MenuUi.Ease(stampAlpha);
                for (int i = 0; i < corners.Length; i++)
                {
                    if (corners[i] != null) corners[i].color = Ink.A(PlaceLedger.IronGallDeep, 0.84f * cornerFade);
                    if (cornerHalos[i] != null) cornerHalos[i].color = Ink.A(Ink.Parchment, 0.62f * cornerFade);
                }
                if (footerWash != null) footerWash.color = Ink.A(Ink.Parchment, Mathf.Lerp(0.88f, 0f, MenuUi.Ease(stampAlpha)));
                if (footerText != null)
                {
                    float s = MenuUi.Ease(stampAlpha);
                    var ft = (RectTransform)footerText.transform;
                    ft.anchoredPosition = new Vector2(0f, Mathf.Lerp(44f, 24f, s));
                    footerText.color = Ink.A(PlaceLedger.IronGallDeep, Mathf.Lerp(0.94f, 0.64f, s));
                }
                float sh = Mathf.Sin(shutterAlpha * Mathf.PI) * 0.16f;
                shutterImg.color = Ink.A(Ink.Parchment, sh);
            }
        }

        void LateUpdate()
        {
            // Apply viewfinder camera transform directly at order 110 (after CinemachineBrain 100, before ParallaxLayer 120)
            // so panning & zooming drive live 2.5D parallax even while Time.timeScale == 0 (frozen time).
            if (!active) return;
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;
            float baseOrtho = StreetFraming.LastBaseOrtho > 0.1f ? StreetFraming.LastBaseOrtho : cam.orthographicSize;
            StreetFraming.ClampViewfinder(ref focus, baseOrtho, zoom, cam.aspect);
            cam.orthographicSize = baseOrtho * Mathf.Clamp(zoom, MinZoom, MaxZoom);
            var cp = cam.transform.position;
            cam.transform.position = new Vector3(focus.x, focus.y, cp.z);
        }
    }
}
