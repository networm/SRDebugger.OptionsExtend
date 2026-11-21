using SRDebugger.UI.Tabs;
using UnityEngine;

namespace SRDebugger.OptionsExtend
{
    /// <summary>
    /// Finds the vendor Options tab and swaps in <see cref="ExtendedOptionsTabController"/>
    /// without replacing StompyRobot files.
    /// </summary>
    public sealed class OptionsExtendBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterSceneLoad()
        {
            EnsureRunner();
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload()
        {
            _runner = null;
        }
#endif

        private static OptionsExtendBootstrap _runner;

        private static void EnsureRunner()
        {
            if (_runner != null)
            {
                return;
            }

            var go = new GameObject("SRDebuggerOptionsExtend");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            _runner = go.AddComponent<OptionsExtendBootstrap>();
        }

        private void Update()
        {
            TryPatch();
        }

        private static void TryPatch()
        {
            var originals = Object.FindObjectsOfType<OptionsTabController>(true);
            for (var i = 0; i < originals.Length; i++)
            {
                Patch(originals[i]);
            }
        }

        private static void Patch(OptionsTabController original)
        {
            if (original == null)
            {
                return;
            }

            if (original.GetComponent<ExtendedOptionsTabController>() != null)
            {
                return;
            }

            var content = original.ContentContainer;
            if (content != null)
            {
                for (var i = content.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(content.GetChild(i).gameObject);
                }
            }

            original.enabled = false;
            ExtendedOptionsTabController.PendingCopy = original;
            original.gameObject.AddComponent<ExtendedOptionsTabController>();
            Object.DestroyImmediate(original);
        }
    }
}
