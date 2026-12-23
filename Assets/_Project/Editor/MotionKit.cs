using Rossi.Data;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Builds the motion set out of the humanoid clips that came with the installed packages. The clips are only referenced, never changed.
    /// Speeds and contact times were measured on the skeleton of the game. Values changed in the Inspector are kept on later runs.
    /// </summary>
    public static class MotionKit
    {
        private const string Shared = "Assets/Plugins/RootMotion/Shared Demo Assets/Humanoid Animations/", Demo = "Assets/Plugins/RootMotion/PuppetMaster/_DEMOS",
            Asset = CityKit.Root + "Data/Motion set.asset";

        /// <summary>Create the motion set when it is missing and give it to every game configuration without one.</summary>
        [MenuItem("Rossi/Kit/Build motion set")]
        public static void Build()
        {
            var set = AssetDatabase.LoadAssetAtPath<MotionSO>(Asset);
            if (!set)
            {
                set = Fill(ScriptableObject.CreateInstance<MotionSO>());
                AssetDatabase.CreateAsset(set, Asset);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:GameConfigSO"))
            {
                var config = AssetDatabase.LoadAssetAtPath<GameConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (config.motion) continue;
                config.motion = set;
                EditorUtility.SetDirty(config);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Motion set ready.");
        }

        private static MotionSO Fill(MotionSO set)
        {
            set.idle = Clip(Shared, "Idle");
            set.crouch = Clip(Shared, "Crouch Idle");
            set.aim = Clip(Shared, "Aim MP-40 Standing Breathe");
            set.walk = Step(Clip(Shared, "Walk 2"), 1.5f, .25f);
            set.run = Step(Clip("Assets/Plugins/Animancer", "Humanoid-Run"), 3.4f, 0);
            set.back = Step(Clip(Shared, "Walk Backwards"), 1.41f, .82f);
            set.left = Step(Clip(Shared, "Strafe L"), 1.13f, .68f);
            set.right = Step(Clip(Shared, "Strafe R"), 1.06f, .28f);
            set.cross = Blow(Clip(Shared, "Boxing"), .67f, 1.21f, 1.85f, 1.5f, .98f);
            set.hook = Blow(Clip(Shared, "Swing Right Loop"), .6f, 1.12f, 1.8f, 1.5f, .88f);
            set.low = Blow(Clip(Demo, "Upperbody Cut"), 0, .27f, .66f, .8f, .92f);
            set.kick = Blow(Clip(Demo, "Kick Low"), .35f, .9f, 1.33f, 1.25f, .8f);
            set.bat = Blow(Clip("Assets/Plugins/Animancer", "Humanoid-GolfSwing"), .5f, 1.37f, 2.1f, 1.35f, 1.05f);
            set.ground = Clip(Demo, "GetUpProne");
            return set;
        }

        private static MotionSO.Stride Step(AnimationClip clip, float speed, float leftFoot) => new() { clip = clip, speed = speed, leftFoot = leftFoot };

        private static MotionSO.Blow Blow(AnimationClip clip, float start, float contact, float end, float rate, float distance) =>
            new() { clip = clip, start = start, contact = contact, end = end, rate = rate, distance = distance };

        private static AnimationClip Clip(string folder, string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder.TrimEnd('/') }))
                foreach (var item in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (item is AnimationClip clip && clip.name == name && clip.isHumanMotion) return clip;
            Debug.LogWarning("Motion clip not found: " + name);
            return null;
        }
    }
}
