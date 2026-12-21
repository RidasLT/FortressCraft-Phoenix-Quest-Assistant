using UnityEngine;
using UnityEngine.UIElements;

namespace InferSSD
{
    public sealed class UIOverlay : MonoBehaviour
    {
        private const string HotbarHost = "Hotbar (Toolkit)";
        private readonly QuestEngine engine = new QuestEngine();
        private readonly HudVisibility visibility = new HudVisibility();
        private MissionManager owner;
        private UIDocument tracker, document;
        private PanelSettings settings;
        private HudView view;
        private UIDocument hotbarDocument;
        private VisualElement hotbarScreen, hotbarBox, hotbarFrame;
        private HotbarAnchor anchor;
        private float next;
        private bool reported;

        private void Update()
        {
            var current = MissionManager.instance;
            if (current == null || !current.isActiveAndEnabled || WorldScript.mLocalPlayer == null)
            {
                if (owner != null || view != null || tracker != null) Release();
                return;
            }
            if (current != owner || (view != null && (tracker == null || document == null)))
            {
                Release();
                owner = current;
            }

            // Every frame, field reads only: follow the game's own gameplay-hotbar state. The retained
            // panel is hidden, never rebuilt, and refreshed before it is revealed again.
            if (!visibility.Step(ReadNativeHud(), out bool reappeared))
            {
                view?.SetShown(false);
                return;
            }
            if (reappeared) next = 0;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .25f;
            if (tracker == null)
            {
                var host = GameObject.Find("Mission Status (Toolkit)");
                if (host != null) tracker = host.GetComponent<UIDocument>();
                if (tracker == null)
                {
                    if (!reported) Debug.LogWarning("[QuestAssistant] Waiting for mission document");
                    reported = true;
                    return;
                }
            }

            var status = tracker.isActiveAndEnabled ? tracker.rootVisualElement?.Q("mission-status") : null;
            var stack = status != null && status.resolvedStyle.display != DisplayStyle.None
                ? status.Q("mission-stack") : null;
            var bounds = Rect.zero;
            QuestEngine.Recipe recipe = null;
            if (stack?.panel != null && WorldScript.mLocalPlayer.mInventory != null)
            {
                foreach (var row in stack.Children())
                {
                    var message = row.Q<Label>("message");
                    if (message == null || message.worldBound.height <= 0 ||
                        message.resolvedStyle.visibility != Visibility.Visible ||
                        row.resolvedStyle.display == DisplayStyle.None) continue;
                    var rect = row.worldBound;
                    if (!(rect.width > 0 && rect.height > 0) || float.IsNaN(rect.yMax)) continue;
                    if (rect.yMax > bounds.yMax) bounds = rect;
                    recipe ??= engine.Describe(message.text ?? "");
                }
            }
            if (bounds.height <= 0 || recipe == null || tracker.panelSettings == null)
            {
                view?.SetShown(false);
                return;
            }
            if (document == null) CreatePanel();
            MeasureHotbar();
            var screen = document.rootVisualElement.worldBound;
            if (screen.width > 0 && screen.height > 0) view.Show(recipe, bounds, screen, anchor);
        }

        // The same inputs HotbarPanelScript.LateUpdate passes to ShortcutToolkitSurface.SetVisible,
        // plus the bound surface's real display state. No keyboard input is read.
        private NativeHud ReadNativeHud()
        {
            var bar = NativeHotbarObject();
            var ui = UIManager.instance;
            var hud = new NativeHud
            {
                HotbarActive = bar != null && bar.activeInHierarchy,
                HotBarShown = UIManager.HotBarShown,
                HudShown = UIManager.HudShown,
                Screenshot = CamDetail.mbPrepareForScreenshot,
                BlockPicker = ui != null && ui.BlockSelectPanel != null && ui.BlockSelectPanel.activeInHierarchy,
            };
            if (!HudVisibility.Visible(hud)) return hud;
            BindHotbar(bar.transform);
            hud.SurfaceFound = hotbarScreen != null;
            hud.SurfaceDisplayed = hud.SurfaceFound && hotbarScreen.style.display.value != DisplayStyle.None;
            return hud;
        }

        private static GameObject NativeHotbarObject()
        {
            // HotbarPanelScript gives the creative manager priority in the same way.
            if (HotBarManager.mbInited)
            {
                var creative = HotBarManager.instance;
                return creative != null ? creative.HotBar : null;
            }
            if (SurvivalHotBarManager.mbInited)
            {
                var survival = SurvivalHotBarManager.instance;
                return survival != null ? survival.HotBar : null;
            }
            return null;
        }

        // HotbarPanelScript disposes its Toolkit surface whenever the HotBar object is deactivated
        // (scanner, pause, HUD off) and rebuilds it on return, so the binding is re-checked each frame.
        private void BindHotbar(Transform bar)
        {
            if (hotbarDocument != null && hotbarDocument.panelSettings != null &&
                hotbarScreen != null && hotbarScreen.panel != null && hotbarBox != null) return;
            hotbarDocument = null;
            hotbarScreen = hotbarBox = hotbarFrame = null;
            var host = bar.Find(HotbarHost);
            var doc = host != null ? host.GetComponent<UIDocument>() : null;
            if (doc == null || doc.panelSettings == null || !doc.isActiveAndEnabled) return;
            var screen = doc.rootVisualElement?.Q("shortcut-screen");
            var box = screen?.Q("hotbar");
            if (box == null || screen.panel == null) return;
            hotbarDocument = doc;
            hotbarScreen = screen;
            hotbarBox = box;
            // The strip's own frame is a direct child; the hotpick has another one deeper down.
            foreach (var child in box.Children())
                if (child.ClassListContains("fc-panel__frame")) { hotbarFrame = child; break; }
        }

        private void MeasureHotbar()
        {
            if (hotbarBox == null || hotbarBox.panel == null) return;
            var panel = hotbarBox.panel.visualTree.worldBound;
            var box = hotbarBox.worldBound;
            // The frame art's slices, read live, times the hotbar's own transform scale (x2 at 1440p).
            float layoutHeight = hotbarBox.layout.height;
            float transformScale = layoutHeight > 0 ? box.height / layoutHeight : 1;
            var frameStyle = hotbarFrame?.resolvedStyle;
            float inset = HotbarAnchor.FrameInset(frameStyle?.unitySliceBottom ?? 0,
                frameStyle?.unitySliceScale ?? 0, transformScale);
            var measured = HotbarAnchor.FromPanel(panel.x, panel.y, panel.width, panel.height,
                box.x, box.y, box.width, box.height, inset);
            if (!measured.Known || !measured.Differs(anchor)) return;
            anchor = measured;
            Debug.Log($"[QuestAssistant] hotbar anchor {Screen.width}x{Screen.height} box={box} " +
                $"frameInset={inset:0.##} panel={panel}");
        }

        private void CreatePanel()
        {
            // Clone the tracker settings so UI scale follows the native mission surface.
            settings = Instantiate(tracker.panelSettings);
            settings.sortingOrder = tracker.panelSettings.sortingOrder + 1;
            var host = new GameObject("Quest Assistant HUD");
            host.SetActive(false);
            document = host.AddComponent<UIDocument>();
            document.panelSettings = settings;
            host.SetActive(true);
            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            view = new HudView();
            root.Add(view);
        }

        private void OnDisable() => Release();

        private void Release()
        {
            if (document != null)
            {
                document.gameObject.SetActive(false);
                Destroy(document.gameObject);
            }
            if (settings != null) Destroy(settings);
            document = tracker = null;
            settings = null;
            owner = null;
            view = null;
            // Only references to the game's hotbar are dropped; its document is never touched.
            hotbarDocument = null;
            hotbarScreen = hotbarBox = hotbarFrame = null;
            anchor = default;
            visibility.Reset();
            engine.Clear();
            reported = false;
            next = 0;
        }
    }
}
