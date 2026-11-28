using System;
using System.Reflection;
using UnityEngine;

namespace HSControl
{
    /// <summary>
    /// Cooperative native Aibu speed assist. The game OWNS the hand and
    /// DragStart/FinishDrag lifecycle; this adapter NEVER changes
    /// HandCtrl.action, HandCtrl.actionUseItem, or forces a synthetic drag.
    /// This keeps native body-part selection fully interactive, and avoids
    /// stop/restart flicker when an input target changes.
    /// </summary>
    internal sealed class HSControlAibuDriver
    {
        private const BindingFlags Flags = BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly FieldInfo ActionField =
            typeof(HandCtrl).GetField("action", Flags);
        private HandCtrl observedHand;
        private HFlag observedFlags;
        private bool completed;
        private bool finishSignalled;

        internal bool Running {
            get { return observedHand != null && observedFlags != null &&
                Action(observedHand) == 1; }
        }

        internal bool TakeCompleted() {
            bool result = completed;
            completed = false;
            return result;
        }

        private static int Action(HandCtrl hand) {
            if (hand == null || ActionField == null) return -1;
            try { return Convert.ToInt32(ActionField.GetValue(hand)); }
            catch { return -1; }
        }

        internal void Stop(HSceneProc scene) {
            // Never FinishDrag, restore a selected body part, or write hand
            // action=0. All those operations belong to the original game.
            observedHand = null;
            observedFlags = null;
        }

        internal void Clear(HSceneProc scene) {
            Stop(scene);
            completed = false;
            finishSignalled = false;
        }

        internal bool Tick(HSceneProc scene, HFlag flags, float speed, float dt) {
            if (scene == null || flags == null || scene.hand == null ||
                !HSControlActionRules.IsAutoCaressContinuationState(
                    (int)flags.mode, flags.nowAnimStateName)) {
                Clear(scene);
                return false;
            }

            if (flags.gaugeFemale < 95f)
                finishSignalled = false;

            // Yield on mouse presses and secondary hand input. The native
            // HandCtrl may itself transition to a different body area.
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) ||
                Action(scene.hand1) > 0) {
                Stop(scene);
                return false;
            }

            if (Action(scene.hand) != 1) {
                Stop(scene);
                return false;
            }

            observedHand = scene.hand;
            observedFlags = flags;
            // Change only playback speed of an already-existing native
            // caress, without synthesizing stimulation or altering its gauge.
            flags.speed = Mathf.Clamp01(speed);
            if (!finishSignalled && flags.gaugeFemale >= 99.5f) {
                completed = true;
                finishSignalled = true;
            }
            return true;
        }
    }
}
