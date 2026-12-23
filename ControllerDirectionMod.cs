using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(ControllerDirection.ControllerDirectionMod), "ControllerDirection", ControllerDirection.ControllerDirectionMod.ModVersion, "henderjj")]
[assembly: MelonGame("Incuvo", "Green Hell VR")]
[assembly: AssemblyVersion(ControllerDirection.ControllerDirectionMod.ModVersion)]
[assembly: AssemblyFileVersion(ControllerDirection.ControllerDirectionMod.ModVersion)]
[assembly: HarmonyDontPatchAll]

namespace ControllerDirection
{
    // No game types in this class, so it can still load and report a clear error if a game update removes them.
    public class ControllerDirectionMod : MelonMod
    {
        public const string ModVersion = "1.0.0";

        internal static MelonLogger.Instance Log;
        internal static MelonPreferences_Entry<bool> Enabled;
        internal static MelonPreferences_Entry<float> YawOffsetDegrees;
        internal static MelonPreferences_Entry<bool> DebugLogging;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance;
            var category = MelonPreferences.CreateCategory("ControllerDirection");
            Enabled = category.CreateEntry("Enabled", true, description: "Smooth movement follows the left controller instead of the head");
            YawOffsetDegrees = category.CreateEntry("YawOffsetDegrees", 0f, description: "Added to the controller's heading. Positive turns the walking direction right, negative left");
            DebugLogging = category.CreateEntry("DebugLogging", false, description: "Log headings once per second while moving, and every switch between controller and head direction");

            try
            {
                ApplyPatch();
                Log.Msg($"Patched BNG.SmoothLocomotion.UpdateMovement. Enabled={Enabled.Value}, YawOffsetDegrees={YawOffsetDegrees.Value}, DebugLogging={DebugLogging.Value}");
            }
            catch (Exception e)
            {
                Log.Error($"Patch not applied, the game keeps its normal head direction: {e}");
            }
        }

        // Separate method, so the game types in MovementPatch are only loaded inside the try block above.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ApplyPatch() => MovementPatch.Apply(HarmonyInstance);
    }
}
