using UnityEngine;
using UnityEngine.UIElements;

namespace InferSSD
{
    public sealed class UIOverlay : MonoBehaviour
    {
        private readonly QuestEngine engine = new QuestEngine();
        private MissionManager owner;
        private UIDocument tracker, document;
        private PanelSettings settings;
        private HudView view;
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
                if (view != null) view.style.display = DisplayStyle.None;
                return;
            }
            if (document == null) CreatePanel();
            var screen = document.rootVisualElement.worldBound;
            if (screen.width > 0 && screen.height > 0) view.Show(recipe, bounds, screen);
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
            engine.Clear();
            reported = false;
            next = 0;
        }
    }
}
