using UnityEngine;

namespace InferSSD
{
    public class QuestAssistant : FortressCraftMod
    {
        private UIOverlay overlay;

        public override ModRegistrationData Register()
        {
            if (!Application.isBatchMode && overlay == null)
            {
                overlay = gameObject.AddComponent<UIOverlay>();
                Debug.Log("[QuestAssistant] UI Toolkit v0.1.3 registered");
            }
            return new ModRegistrationData();
        }

        private void OnDisable() { if (overlay != null) overlay.enabled = false; }
        private void OnEnable() { if (overlay != null) overlay.enabled = true; }
        private void OnDestroy() { if (overlay != null) Destroy(overlay); }
    }
}
