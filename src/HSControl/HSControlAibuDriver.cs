using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace HSControl
{
    /// <summary>
    /// A native Aibu segment can be started by the current scene's auto speed
    /// setting, but NEVER by restarting the native drag every few frames.
    /// Human input has priority; a mouse click releases our synthetic drag
    /// once, and the character's own HandCtrl can select the next body area.
    /// </summary>
    internal sealed class HSControlAibuDriver
    {
        private const BindingFlags Flags = BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly FieldInfo ActionField =
            typeof(HandCtrl).GetField("action", Flags);
        private static readonly FieldInfo ActionUseField =
            typeof(HandCtrl).GetField("actionUseItem", Flags);
        private static readonly FieldInfo AreasField =
            typeof(HandCtrl).GetField("useAreaItems", Flags);
        private static readonly FieldInfo UsedItemsField =
            typeof(HandCtrl).GetField("useItems", Flags);

        private HandCtrl observedHand;
        private HFlag observedFlags;
        private bool ownsSyntheticDrag;
        private int ownedUseId = -1;
        private float manualCooldown, gaugeStalledFor, gaugeTick;
        private float previousGauge = -1f;
        private bool completed, finishSignalled;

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
            return ReadInt(ActionField, hand);
        }

        private static int ReadInt(FieldInfo field, object owner) {
            if (field == null || owner == null) return -1;
            try { return Convert.ToInt32(field.GetValue(owner)); }
            catch { return -1; }
        }

        private static bool Assign(FieldInfo field, object owner, int value) {
            if (field == null || owner == null) return false;
            try {
                object typed = field.FieldType.IsEnum ?
                    Enum.ToObject(field.FieldType, value) :
                    Convert.ChangeType(value, field.FieldType);
                field.SetValue(owner, typed);
                return ReadInt(field, owner) == value;
            } catch { return false; }
        }

        private static int MemberInt(object owner, string name) {
            if (owner == null) return -1;
            try {
                Type type = owner.GetType();
                FieldInfo field = type.GetField(name, Flags);
                if (field != null) return Convert.ToInt32(field.GetValue(owner));
                PropertyInfo property = type.GetProperty(name, Flags);
                if (property != null)
                    return Convert.ToInt32(property.GetValue(owner, null));
            } catch { }
            return -1;
        }

        private static int NativeUseArea(HandCtrl hand) {
            if (hand == null || AreasField == null || ActionUseField == null)
                return -1;
            try {
                IEnumerable areas = AreasField.GetValue(hand) as IEnumerable;
                Array items = UsedItemsField == null ? null :
                    UsedItemsField.GetValue(hand) as Array;
                if (areas == null) return -1;
                foreach (object item in areas) {
                    int kind = MemberInt(item, "kindTouch");
                    int id = MemberInt(item, "idUse");
                    if (kind < 2 || kind > 7 || id < 0) continue;
                    if (items != null && (id >= items.Length ||
                        items.GetValue(id) == null)) continue;
                    return id;
                }
            } catch { }
            return -1;
        }

        internal void Stop(HSceneProc scene) {
            if (ownsSyntheticDrag && observedHand != null &&
                observedFlags != null && Action(observedHand) == 1 &&
                ReadInt(ActionUseField, observedHand) == ownedUseId) {
                // Only release the exact action we created, one time.
                // Do NOT write actionUseItem back: the user may have
                // selected a different body part while our drag was live.
                if (Assign(ActionField, observedHand, 0))
                    observedFlags.FinishDrag();
            }
            observedHand = null;
            observedFlags = null;
            ownsSyntheticDrag = false;
            ownedUseId = -1;
            previousGauge = -1f;
            gaugeStalledFor = gaugeTick = 0f;
        }

        internal void Clear(HSceneProc scene) {
            Stop(scene);
            manualCooldown = 0f;
            completed = false;
            finishSignalled = false;
        }

        private void PaceGauge(HFlag flags, HandCtrl hand, float speed, float dt) {
            if (!ownsSyntheticDrag || hand == null || hand.nowMES == null)
                return;
            float actual = flags.gaugeFemale;
            if (previousGauge < 0f || actual > previousGauge + .01f) {
                gaugeStalledFor = gaugeTick = 0f;
            } else {
                gaugeStalledFor += dt;
                gaugeTick += dt;
            }
            previousGauge = actual;
            // Native simulation normally advances the gauge. Only an
            // actual stalled synthetic drag gets conservative assistance;
            // never multiply the original 5x rate every Update.
            if (gaugeStalledFor >= .45f && gaugeTick >= .25f &&
                flags.gaugeFemale < 99.5f) {
                gaugeTick = 0f;
                float amount = Mathf.Clamp01(speed) *
                    Mathf.Clamp(flags.rateDragGauge, .1f, 2f) * .25f;
                if (amount > 0f)
                    flags.FemaleGaugeUp(amount, false,
                        hand.nowMES.stateMotion == 0);
                previousGauge = flags.gaugeFemale;
            }
        }

        internal bool Tick(HSceneProc scene, HFlag flags, float speed, float dt) {
            float delta = Mathf.Clamp(dt, 0f, .1f);
            if (scene == null || flags == null || scene.hand == null ||
                !HSControlActionRules.IsAutoCaressContinuationState(
                    (int)flags.mode, flags.nowAnimStateName)) {
                Clear(scene);
                return false;
            }
            if (flags.gaugeFemale < 95f) finishSignalled = false;

            // Mouse/secondary hand always wins. The cooldown prevents
            // reacquisition from swallowing a second body-part click.
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) ||
                Action(scene.hand1) > 0) {
                Stop(scene);
                manualCooldown = .95f;
                return false;
            }
            manualCooldown = Mathf.Max(0f, manualCooldown - delta);

            if (observedHand != null &&
                (!ReferenceEquals(observedHand, scene.hand) ||
                 !ReferenceEquals(observedFlags, flags))) {
                Stop(scene);
                manualCooldown = .95f;
                return false;
            }

            if (ownsSyntheticDrag && (Action(scene.hand) != 1 ||
                ReadInt(ActionUseField, scene.hand) != ownedUseId)) {
                // Game took over or changed its target; do not stomp it.
                observedHand = null;
                observedFlags = null;
                ownsSyntheticDrag = false;
                ownedUseId = -1;
                manualCooldown = .95f;
                return false;
            }

            if (Action(scene.hand) != 1 && !ownsSyntheticDrag) {
                if (manualCooldown > 0f || flags.gaugeFemale >= 99.5f ||
                    !HSControlActionRules.IsAutoCaressState(
                        (int)flags.mode, flags.nowAnimStateName, flags.rely))
                    return false;
                int nativeId = NativeUseArea(scene.hand);
                if (nativeId < 0) return false;
                int previous = ReadInt(ActionUseField, scene.hand);
                if (!Assign(ActionUseField, scene.hand, nativeId))
                    return false;
                if (!flags.DragStart()) {
                    Assign(ActionUseField, scene.hand, previous);
                    manualCooldown = .5f;
                    return false;
                }
                if (!Assign(ActionField, scene.hand, 1)) {
                    flags.FinishDrag();
                    Assign(ActionUseField, scene.hand, previous);
                    manualCooldown = .5f;
                    return false;
                }
                ownsSyntheticDrag = true;
                ownedUseId = nativeId;
                previousGauge = flags.gaugeFemale;
                gaugeStalledFor = gaugeTick = 0f;
            }

            if (Action(scene.hand) != 1) return false;
            observedHand = scene.hand;
            observedFlags = flags;
            flags.speed = Mathf.Clamp01(speed);
            PaceGauge(flags, scene.hand, speed, delta);

            if (!finishSignalled && flags.gaugeFemale >= 99.5f) {
                completed = true;
                finishSignalled = true;
                Stop(scene);
            }
            return true;
        }
    }
}
