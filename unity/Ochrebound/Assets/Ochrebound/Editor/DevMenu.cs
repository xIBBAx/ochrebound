using UnityEditor;

namespace Ochrebound.EditorTools
{
    /// <summary>Editor-only switches for the dev hooks (never in a player build).</summary>
    public static class DevMenu
    {
        const string Stage = "ochre.dev_stage";

        [MenuItem("Ochrebound/Dev/World Stage 1 (play mode)")]
        static void ToggleStage() => SessionState.SetInt(Stage, SessionState.GetInt(Stage, 0) == 1 ? 0 : 1);

        [MenuItem("Ochrebound/Dev/World Stage 1 (play mode)", true)]
        static bool ToggleStageCheck() { Menu.SetChecked("Ochrebound/Dev/World Stage 1 (play mode)", SessionState.GetInt(Stage, 0) == 1); return true; }
    }
}
