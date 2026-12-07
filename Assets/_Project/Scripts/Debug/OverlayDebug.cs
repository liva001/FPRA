using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.DebugTools
{
    /// <summary>
    /// Overlay diagnostik (F1) untuk desainer/QA: jarak ke ancaman, status onset,
    /// jarak ke tempat sembunyi, dan status encounter. Tidak memengaruhi gameplay.
    /// </summary>
    public class OverlayDebug : MonoBehaviour
    {
        public bool visible = false;
        public KeyCode toggleKey = KeyCode.F1;

        GUIStyle _style;
        static OverlayDebug _instance;

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(toggleKey)) visible = !visible;
#endif
        }

        void OnGUI()
        {
            if (!visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
                _style.normal.textColor = Color.white;
            }

            var zone = FindZone();
            var watcher = FindObjectOfType<ThreatWatcher>();
            var player = GameObject.FindWithTag("Player");

            string text = "<b>QA overlay</b>  [F1]\n";
            text += "encounter: " + (TelemetryState.CurrentEncounter ?? "-") + "\n";
            if (zone != null)
            {
                text += "zona: " + zone.encounterId + " seq=" + zone.Index +
                        " run=" + zone.Running + " caught=" + zone.WasCaught +
                        " scare=" + zone.ScareFired + "\n";
                if (zone.hideSpot != null && player != null)
                    text += "jarak hide: " +
                            Vector3.Distance(player.transform.position, zone.hideSpot.transform.position)
                                .ToString("F1") + " m\n";
            }
            if (watcher != null)
            {
                text += "ancaman: " + watcher.threatId + " state=" + watcher.state +
                        " dist=" + (float.IsNaN(watcher.Distance) ? "-" : watcher.Distance.ToString("F1")) +
                        " vis=" + (watcher.Visible ? 1 : 0) + "\n";
            }
            if (player != null)
            {
                text += "pos: " + player.transform.position.ToString("F1") + "\n";
            }
            text += "fps: " + Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)) +
                    "  hiding=" + (TelemetryState.Hiding ? 1 : 0) + "\n";

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(10, 10, 420, 190), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(20, 16, 400, 180), text, _style);
        }

        static FfhfGame.Encounters.EncounterZone FindZone()
        {
            foreach (var zone in FfhfGame.Encounters.EncounterZone.All)
                if (zone != null && zone.Running) return zone;
            return null;
        }
    }
}
