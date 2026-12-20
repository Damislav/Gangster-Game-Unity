using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>Image reconstruction used when the scene renders below screen resolution.</summary>
    public enum Upscaler { Off, DLSS, FSR, STP }
    /// <summary>How far below screen resolution the scene renders.</summary>
    public enum RenderScale { Performance, Balanced, Quality, Native }
    /// <summary>Edge smoothing used when no upscaler is active.</summary>
    public enum EdgeSmoothing { Off, FXAA, SMAA, TAA }
    /// <summary>Generic quality ladder for one effect.</summary>
    public enum Tier { Off, Low, Medium, High }
    /// <summary>Largest texture size kept in memory.</summary>
    public enum TextureSize { Quarter, Half, Full, Ultra }
    /// <summary>How graphic violence is shown.</summary>
    public enum Gore { Low, High, Full }
    /// <summary>Window behaviour.</summary>
    public enum WindowMode { Exclusive, Borderless, Windowed }

    /// <summary>Every graphics choice a player can make. Saved as JSON next to the player's games.</summary>
    [Serializable]
    public struct GraphicsChoices
    {
        [Header("Display"), Tooltip("Window behaviour.")] public WindowMode window;
        [Tooltip("Width in pixels. Zero keeps the desktop size."), Min(0)] public int width;
        [Tooltip("Height in pixels. Zero keeps the desktop size."), Min(0)] public int height;
        [Tooltip("Wait for the monitor before showing a frame.")] public bool vsync;
        [Tooltip("Frames per second limit. Zero is unlimited."), Min(0)] public int frameCap;
        [Tooltip("High dynamic range output on monitors that support it.")] public bool hdr;
        [Header("Upscaling and edges"), Tooltip("Image reconstruction.")] public Upscaler upscaler;
        [Tooltip("Render scale used by the upscaler.")] public RenderScale scale;
        [Tooltip("Edge smoothing without an upscaler.")] public EdgeSmoothing edges;
        [Header("Light"), Tooltip("Indirect light bouncing between street and facades.")] public Tier bounceLight;
        [Tooltip("Reflections on wet cobbles, glass and lacquer.")] public Tier reflections;
        [Tooltip("Soft darkening in corners.")] public Tier occlusion;
        [Tooltip("Light shafts and lamp halos.")] public Tier fog;
        [Header("Shadows and geometry"), Tooltip("Shadow resolution.")] public Tier shadows;
        [Tooltip("Shadow distance in metres."), Range(40, 400)] public float shadowDistance;
        [Tooltip("Blur shadows with distance from the caster.")] public bool softShadows;
        [Tooltip("Higher keeps detailed models further away."), Range(.5f, 3)] public float detail;
        [Tooltip("Keep paving sharp at low angles.")] public bool anisotropic;
        [Tooltip("Largest texture size.")] public TextureSize textures;
        [Header("City life"), Tooltip("Share of the traffic pool in use."), Range(0, 1)] public float traffic;
        [Tooltip("Share of the pedestrian pool in use."), Range(0, 1)] public float pedestrians;
        [Tooltip("Bodies simulated at the same time."), Range(1, 20)] public int ragdolls;
        [Tooltip("Blood marks kept on the street."), Range(0, 128)] public int bloodMarks;
        [Tooltip("Seconds before a blood mark fades."), Range(5, 600)] public float bloodSeconds;
        [Tooltip("How graphic violence is shown.")] public Gore gore;
        [Header("Film"), Tooltip("Brightness offset in stops."), Range(-2, 2)] public float brightness;
        [Tooltip("Film grain strength."), Range(0, 1)] public float grain;
        [Tooltip("Glow around lamps and neon."), Range(0, 1)] public float bloom;
        [Tooltip("Blur fast motion.")] public bool motionBlur;
        [Tooltip("Lens blur in sit-downs and close street views.")] public bool depthOfField;
    }

    /// <summary>A named starting point in the settings menu.</summary>
    [Serializable]
    public struct GraphicsPreset
    {
        [Tooltip("Name shown in the menu.")] public string name;
        [Tooltip("Values applied by this preset.")] public GraphicsChoices choices;
    }

    /// <summary>Presets and hardware budgets behind the settings menu.</summary>
    [CreateAssetMenu(menuName = "Rossi/Graphics settings")]
    public sealed class GraphicsSettingsSO : ScriptableObject
    {
        [Tooltip("Presets from lightest to heaviest.")] public GraphicsPreset[] presets;
        [Tooltip("Preset used on first launch."), Min(0)] public int firstLaunch = 2;
        [Header("Budgets"), Tooltip("Render scale in percent for Performance, Balanced, Quality and Native.")] public float[] renderScale = { 50, 58, 67, 100 };
        [Tooltip("Sun shadow map size for Off, Low, Medium and High.")] public int[] shadowMap = { 512, 1024, 2048, 4096 };
        [Tooltip("Share of the lens blur strength at the near sit-down camera."), Range(0, 1)] public float lensBlur = .6f;
    }
}
