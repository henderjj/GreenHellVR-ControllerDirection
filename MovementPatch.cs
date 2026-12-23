using System;
using System.Reflection;
using BNG;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SpatialTracking;
using UnityEngine.XR;
using Mode = BNG.SmoothLocomotion.SmoothMovementMode;

namespace ControllerDirection
{
    /// <summary>
    /// The game contains an unused "Controller" movement mode. For the duration of each UpdateMovement call of the
    /// local player, this selects that mode and hands it a transform that only carries a clean yaw. The game's own
    /// code does everything else (speed, stamina, slopes, gravity, collision). Both fields are restored afterwards.
    /// </summary>
    internal static class MovementPatch
    {
        // Only slows down jumps that no wrist makes, e.g. when the controller is tipped backwards over the top.
        private const float MaxTurnPerSecond = 720f;
        // After a longer pause the previous heading says nothing about the current one.
        private const float HeadingMemorySeconds = 0.25f;

        internal struct Saved
        {
            public bool Changed;
            public Mode Mode;
            public Transform Controller;
        }

        private static AccessTools.FieldRef<SmoothLocomotion, Mode> modeField;
        private static AccessTools.FieldRef<SmoothLocomotion, Transform> controllerField;

        private static SmoothLocomotion owner;
        private static TrackedPoseDriver driver;
        private static Transform aim;
        private static Transform heading;
        private static float nextSearchTime;

        private static float lastRelativeYaw;
        private static float lastYawTime = float.NegativeInfinity;

        private static string lastStatus;
        private static float nextDebugTime;
        private static bool announced;
        private static bool errorLogged;

        internal static void Apply(HarmonyLib.Harmony harmony)
        {
            MethodInfo target = AccessTools.DeclaredMethod(typeof(SmoothLocomotion), "UpdateMovement", Type.EmptyTypes)
                ?? throw new MissingMethodException("BNG.SmoothLocomotion", "UpdateMovement");
            modeField = AccessTools.FieldRefAccess<SmoothLocomotion, Mode>("smoothMovementMode");
            controllerField = AccessTools.FieldRefAccess<SmoothLocomotion, Transform>("movementController");
            harmony.Patch(target,
                prefix: new HarmonyMethod(typeof(MovementPatch), nameof(Prefix)),
                finalizer: new HarmonyMethod(typeof(MovementPatch), nameof(Restore)));
        }

        private static void Prefix(SmoothLocomotion __instance, out Saved __state)
        {
            __state = default;
            try
            {
                if (!ControllerDirectionMod.Enabled.Value || !IsLocalPlayer(__instance)) return;
                if (!TryGetHeading(__instance, out float yaw, out string problem))
                {
                    SetStatus("head direction: " + problem);
                    return;
                }
                SetStatus("left controller direction");

                if (heading == null)
                {
                    var go = new GameObject("ControllerDirection heading") { hideFlags = HideFlags.HideAndDontSave };
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    heading = go.transform;
                }
                heading.rotation = Quaternion.Euler(0f, yaw, 0f);

                __state = new Saved { Changed = true, Mode = modeField(__instance), Controller = controllerField(__instance) };
                controllerField(__instance) = heading;
                modeField(__instance) = Mode.Controller;
                Report(__instance, yaw);
            }
            catch (Exception e)
            {
                // Nothing below this point: the game continues with whatever is set, so undo a half-done switch.
                Undo(__instance, __state);
                __state = default;
                if (!errorLogged)
                {
                    errorLogged = true;
                    ControllerDirectionMod.Log.Error($"Using head direction because of an error (logged once): {e}");
                }
            }
        }

        // A finalizer also runs if UpdateMovement throws. Returning void lets the game's own exception through.
        private static void Restore(SmoothLocomotion __instance, Saved __state) => Undo(__instance, __state);

        private static void Undo(SmoothLocomotion instance, Saved saved)
        {
            if (!saved.Changed) return;
            modeField(instance) = saved.Mode;
            controllerField(instance) = saved.Controller;
        }

        private static bool IsLocalPlayer(SmoothLocomotion instance)
        {
            GameToolbox toolbox = GameToolbox.Instance;
            if (toolbox == null || toolbox.CharacterManager == null) return false;
            GHPlayer player = toolbox.CharacterManager.CurrentPlayer;
            if (player == null || player.PlayerManager == null || player.PlayerManager.SmoothLocomotion != instance) return false;
            // Offline players are not network-spawned, so IsLocalPlayer only means something once spawned.
            return !player.PlayerManager.IsSpawned || player.PlayerManager.IsLocalPlayer;
        }

        private static bool TryGetHeading(SmoothLocomotion instance, out float yaw, out string problem)
        {
            yaw = 0f;
            if (!FindController(instance)) { problem = "left controller object not found"; return false; }
            if (!driver.isActiveAndEnabled) { problem = "left controller pose is switched off"; return false; }
            if (!IsRotationTracked()) { problem = "left controller not tracked"; return false; }

            float now = Time.fixedTime;
            // Relative to the tracking space, so snap and smooth turns carry over at once and are never slowed down.
            float spaceYaw = driver.transform.parent != null ? driver.transform.parent.eulerAngles.y : 0f;
            bool hasRecent = now - lastYawTime <= HeadingMemorySeconds && now >= lastYawTime;

            Vector3 f = aim.forward, u = aim.up;
            float relative;
            if (HeadingMath.TryGetYaw(f.x, f.y, f.z, u.x, u.z, out float raw))
            {
                relative = HeadingMath.Wrap(raw - spaceYaw);
                if (hasRecent) relative = HeadingMath.MoveTowards(lastRelativeYaw, relative, MaxTurnPerSecond * Time.fixedDeltaTime);
                lastRelativeYaw = relative;
                lastYawTime = now;
            }
            else if (hasRecent) relative = lastRelativeYaw;
            else { problem = "no usable heading"; return false; }

            float offset = ControllerDirectionMod.YawOffsetDegrees.Value;
            if (float.IsNaN(offset) || float.IsInfinity(offset)) offset = 0f;
            yaw = HeadingMath.Wrap(relative + spaceYaw + offset);
            problem = null;
            return true;
        }

        /// <summary>
        /// Finds the left controller's TrackedPoseDriver, which holds the raw tracked pose. The game's own hand offset
        /// object below it corrects the grip angle to where the controller points. Neither follows the hand model.
        /// </summary>
        private static bool FindController(SmoothLocomotion instance)
        {
            if (owner == instance && driver != null && aim != null) return true;
            if (owner == instance && Time.unscaledTime < nextSearchTime) return false;
            if (owner != instance) lastYawTime = float.NegativeInfinity;
            owner = instance;
            nextSearchTime = Time.unscaledTime + 1f;
            driver = null;
            aim = null;
            foreach (TrackedPoseDriver candidate in instance.GetComponentsInChildren<TrackedPoseDriver>(true))
            {
                if (candidate.deviceType != TrackedPoseDriver.DeviceType.GenericXRController
                    || candidate.poseSource != TrackedPoseDriver.TrackedPose.LeftPose) continue;
                if (driver == null || (!driver.isActiveAndEnabled && candidate.isActiveAndEnabled)) driver = candidate;
            }
            if (driver == null) return false;
            HandOffsetFixer offset = driver.GetComponentInChildren<HandOffsetFixer>(true);
            aim = offset != null ? offset.transform : driver.transform;
            if (ControllerDirectionMod.DebugLogging.Value)
                ControllerDirectionMod.Log.Msg($"Using '{aim.name}' below '{driver.name}' of '{instance.transform.root.name}'");
            return true;
        }

        private static bool IsRotationTracked()
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!device.isValid) return false;
            // Rotation is enough: it stays good when the controller is briefly hidden from the headset's cameras.
            if (device.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state))
                return (state & InputTrackingState.Rotation) != 0;
            return !device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || tracked;
        }

        private static void SetStatus(string status)
        {
            if (status == lastStatus) return;
            lastStatus = status;
            if (ControllerDirectionMod.DebugLogging.Value) ControllerDirectionMod.Log.Msg("Now using " + status);
        }

        private static void Report(SmoothLocomotion instance, float yaw)
        {
            if (instance.GetVelocity() <= 0f) return;
            if (!announced)
            {
                announced = true;
                ControllerDirectionMod.Log.Msg("First movement using the left controller's direction.");
            }
            if (!ControllerDirectionMod.DebugLogging.Value || Time.unscaledTime < nextDebugTime) return;
            nextDebugTime = Time.unscaledTime + 1f;
            float tilt = Mathf.Asin(Mathf.Clamp(aim.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            ControllerDirectionMod.Log.Msg($"head yaw {HeadingMath.Wrap(instance.transform.eulerAngles.y):0}, walking yaw {yaw:0}, controller tilt {tilt:0}, wanted speed {instance.GetVelocity():0.00}");
        }
    }
}
