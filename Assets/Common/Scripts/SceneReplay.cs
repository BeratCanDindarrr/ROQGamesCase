using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RoqCase.Common
{
    // Lets a reviewer replay the sequence: R key or the Replay button reloads the active scene.
    // Created automatically, so no scene needs setup.
    public class SceneReplay : MonoBehaviour
    {
        private const float ButtonSize = 0.09f;
        [SerializeField] private Texture2D replayIcon;

        private GUIStyle _style;
        private static int _reloadFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            _reloadFrame = -1;
            if (FindFirstObjectByType<SceneReplay>() != null) return;
            var host = new GameObject(nameof(SceneReplay));
            DontDestroyOnLoad(host);
            host.AddComponent<SceneReplay>();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                Replay();
        }

        private void OnGUI()
        {
            var size = Screen.width * ButtonSize;
            if (replayIcon != null)
            {
                var safe = Screen.safeArea;
                var button = new Rect(safe.xMax - size * 1.18f, Screen.height - safe.yMax + size * 0.18f, size, size);
                if (GUI.Button(button, replayIcon, GUIStyle.none)) Replay();
                return;
            }
            _style ??= new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(size * 0.5f) };
            var rect = new Rect(Screen.width - size * 1.2f, size * 0.2f, size, size);
            if (GUI.Button(rect, "↻", _style))
                Replay();
        }

        public static void Replay()
        {
            // A finale callback and manual replay can both request a reload in the same frame.
            if (_reloadFrame == Time.frameCount) return;
            _reloadFrame = Time.frameCount;
            DOTween.KillAll();
            HitStop.Reset();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
