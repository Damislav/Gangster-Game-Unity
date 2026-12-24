using System;
using System.Globalization;
using System.Collections.Generic;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Graphics menu. A table describes every option once, and the rows are built from it.
    /// Changes are visible immediately and are saved when the menu closes.
    /// </summary>
    internal sealed class SettingsMenu
    {
        private delegate void Write(ref GraphicsChoices choices, float value);

        // Steps is set for lists. Otherwise the option is a slider between Low and High.
        private sealed class Option
        {
            internal string Tab, Name, Hint;
            internal string[] Steps;
            internal float Low, High;
            internal Func<float, string> Format;
            internal Func<GraphicsChoices, float> Read;
            internal Write Write;
            internal Action Show;
        }

        private static readonly string[] onOff = { "Off", "On" }, tiers = { "Off", "Low", "Medium", "High" };
        private static readonly int[] caps = { 0, 30, 60, 120, 144 };

        private readonly GraphicsSettingsManager manager;
        private readonly VisualElement panel, tabs;
        private readonly ScrollView list;
        private readonly Label explain, framerate;
        private readonly List<Option> options = new();
        private readonly List<Button> presets = new(), tabButtons = new();
        private readonly Resolution[] screens;
        private string tab = "Display";
        private float frame = .016f;

        internal SettingsMenu(GraphicsSettingsManager manager, VisualElement root, Action close)
        {
            this.manager = manager;
            panel = root.Q("settings");
            tabs = root.Q("tabs");
            list = root.Q<ScrollView>("options");
            explain = root.Q<Label>("explain");
            framerate = root.Q<Label>("framerate");
            root.Q<Button>("settingsClose").clicked += close;
            screens = Sizes();
            Describe();
            BuildPresets(root.Q("presets"));
            BuildTabs();
            Open(tab);
        }

        /// <summary>Show or hide the menu.</summary>
        internal void Show(bool open)
        {
            if (panel.ClassListContains("open") == open) return;
            Elements.Slide(panel, open);
            if (open) Update();
            else manager.Apply(manager.Current, true);
        }

        /// <summary>Show the frame rate while the player compares options.</summary>
        internal void Measure()
        {
            frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, .08f);
            framerate.text = Mathf.RoundToInt(1 / frame) + " frames per second";
        }

        // ---------------------------------------------------------------- the table
        private void Describe()
        {
            List("Display", "Window", "Borderless keeps other monitors usable. Exclusive can lower input delay.", new[] { "Exclusive fullscreen", "Borderless", "Windowed" }, c => (int)c.window, (ref GraphicsChoices c, float v) => c.window = (WindowMode)v);
            List("Display", "Resolution", "Size of the final image. Takes effect in the built game.", Array.ConvertAll(screens, s => s.width == 0 ? "Desktop" : s.width + " x " + s.height), ReadSize, WriteSize);
            List("Display", "Vertical sync", "Prevents tearing by waiting for the monitor.", onOff, c => c.vsync ? 1 : 0, (ref GraphicsChoices c, float v) => c.vsync = v > 0);
            List("Display", "Frame rate limit", "Used when vertical sync is off.", new[] { "Unlimited", "30", "60", "120", "144" }, c => Mathf.Max(0, Array.IndexOf(caps, c.frameCap)), (ref GraphicsChoices c, float v) => c.frameCap = caps[(int)v]);
            List("Display", "HDR output", HDROutputSettings.main.available ? "Brighter lamps and neon on this monitor." : "This monitor does not report HDR support.", onOff, c => c.hdr ? 1 : 0, (ref GraphicsChoices c, float v) => c.hdr = v > 0);
            Slide("Display", "Brightness", "Moves the whole picture up or down.", -1, 1, v => (v > 0 ? "+" : "") + v.ToString("0.0", CultureInfo.InvariantCulture), c => c.brightness, (ref GraphicsChoices c, float v) => c.brightness = v);

            List("Sharpness", "Upscaler", "Rebuilds a sharp image from fewer pixels. DLSS needs an RTX card.", new[] { "Off", "DLSS", "FSR", "STP" }, c => (int)c.upscaler, (ref GraphicsChoices c, float v) => c.upscaler = (Upscaler)v);
            List("Sharpness", "Upscaler quality", "Performance renders the fewest pixels. Native keeps all of them.", new[] { "Performance", "Balanced", "Quality", "Native" }, c => (int)c.scale, (ref GraphicsChoices c, float v) => c.scale = (RenderScale)v);
            List("Sharpness", "Edge smoothing", "Used when the upscaler is off.", new[] { "Off", "FXAA", "SMAA", "TAA" }, c => (int)c.edges, (ref GraphicsChoices c, float v) => c.edges = (EdgeSmoothing)v);
            List("Sharpness", "Textures", "Lower sizes save video memory.", new[] { "Quarter", "Half", "Full", "Ultra" }, c => (int)c.textures, (ref GraphicsChoices c, float v) => c.textures = (TextureSize)v);
            List("Sharpness", "Anisotropic filtering", "Keeps cobbles sharp at low camera angles.", onOff, c => c.anisotropic ? 1 : 0, (ref GraphicsChoices c, float v) => c.anisotropic = v > 0);

            List("Light", "Global illumination", "Light that bounces between street and brick.", tiers, c => (int)c.bounceLight, (ref GraphicsChoices c, float v) => c.bounceLight = (Tier)v);
            List("Light", "Reflections", "Wet cobbles, shop windows and lacquer.", tiers, c => (int)c.reflections, (ref GraphicsChoices c, float v) => c.reflections = (Tier)v);
            List("Light", "Ambient occlusion", "Soft shade in corners and under cars.", tiers, c => (int)c.occlusion, (ref GraphicsChoices c, float v) => c.occlusion = (Tier)v);
            List("Light", "Volumetric fog", "Halos around street lamps and shafts of evening sun.", tiers, c => (int)c.fog, (ref GraphicsChoices c, float v) => c.fog = (Tier)v);

            List("Shadows and detail", "Shadow quality", "Resolution of sun and moon shadows.", tiers, c => (int)c.shadows, (ref GraphicsChoices c, float v) => c.shadows = (Tier)v);
            Slide("Shadows and detail", "Shadow distance", "Longer distances matter on the tactical map.", 40, 400, v => v.ToString("0", CultureInfo.InvariantCulture) + " m", c => c.shadowDistance, (ref GraphicsChoices c, float v) => c.shadowDistance = Mathf.Round(v / 10) * 10);
            List("Shadows and detail", "Soft shadows", "Shadows blur with distance from the wall that casts them.", onOff, c => c.softShadows ? 1 : 0, (ref GraphicsChoices c, float v) => c.softShadows = v > 0);
            Slide("Shadows and detail", "Model detail", "Keeps full models on screen further away while zooming.", .5f, 3, v => v.ToString("0.0", CultureInfo.InvariantCulture) + "x", c => c.detail, (ref GraphicsChoices c, float v) => c.detail = Mathf.Round(v * 10) / 10);

            Slide("City life", "Traffic", "Cars in the district.", 0, 1, Percent, c => c.traffic, (ref GraphicsChoices c, float v) => c.traffic = v);
            Slide("City life", "Pedestrians", "People on the sidewalks.", 0, 1, Percent, c => c.pedestrians, (ref GraphicsChoices c, float v) => c.pedestrians = v);
            Slide("City life", "Physical bodies", "Soldiers simulated with full physics at the same time.", 1, 20, v => v.ToString("0", CultureInfo.InvariantCulture), c => c.ragdolls, (ref GraphicsChoices c, float v) => c.ragdolls = Mathf.RoundToInt(v));
            List("City life", "Violence", "Low shows small pools only. Full adds heavy splatter.", new[] { "Low", "High", "Full" }, c => (int)c.gore, (ref GraphicsChoices c, float v) => c.gore = (Gore)v);
            Slide("City life", "Blood marks", "Marks kept on the street.", 0, 128, v => v.ToString("0", CultureInfo.InvariantCulture), c => c.bloodMarks, (ref GraphicsChoices c, float v) => c.bloodMarks = Mathf.RoundToInt(v));
            Slide("City life", "Blood lifetime", "Time before the rain washes a mark away.", 5, 600, v => v.ToString("0", CultureInfo.InvariantCulture) + " s", c => c.bloodSeconds, (ref GraphicsChoices c, float v) => c.bloodSeconds = Mathf.Round(v / 5) * 5);

            Slide("Film", "Film grain", "A little 1930s film stock.", 0, 1, Percent, c => c.grain, (ref GraphicsChoices c, float v) => c.grain = v);
            Slide("Film", "Bloom", "Glow around lamps and neon.", 0, 1, Percent, c => c.bloom, (ref GraphicsChoices c, float v) => c.bloom = v);
            List("Film", "Motion blur", "Blurs fast cars and punches.", onOff, c => c.motionBlur ? 1 : 0, (ref GraphicsChoices c, float v) => c.motionBlur = v > 0);
            List("Film", "Depth of field", "Lens blur in sit-downs and close street views.", onOff, c => c.depthOfField ? 1 : 0, (ref GraphicsChoices c, float v) => c.depthOfField = v > 0);
        }

        private void List(string tabName, string name, string hint, string[] steps, Func<GraphicsChoices, float> read, Write write) =>
            options.Add(new Option { Tab = tabName, Name = name, Hint = hint, Steps = steps, Read = read, Write = write });

        private void Slide(string tabName, string name, string hint, float low, float high, Func<float, string> format, Func<GraphicsChoices, float> read, Write write) =>
            options.Add(new Option { Tab = tabName, Name = name, Hint = hint, Low = low, High = high, Format = format, Read = read, Write = write });

        private static string Percent(float share) => Mathf.RoundToInt(share * 100) + "%";

        // ---------------------------------------------------------------- screen sizes
        private static Resolution[] Sizes()
        {
            var sizes = new List<Resolution> { default };        // zero means the desktop size
            foreach (var mode in Screen.resolutions)
                if (!sizes.Exists(s => s.width == mode.width && s.height == mode.height)) sizes.Add(mode);
            return sizes.ToArray();
        }

        private float ReadSize(GraphicsChoices c) => Mathf.Max(0, Array.FindIndex(screens, s => s.width == c.width && s.height == c.height));

        private void WriteSize(ref GraphicsChoices c, float step)
        {
            c.width = screens[(int)step].width;
            c.height = screens[(int)step].height;
        }

        // ---------------------------------------------------------------- building
        private void BuildPresets(VisualElement row)
        {
            var catalog = manager.Catalog.presets;
            for (int i = 0; i < catalog.Length; i++)
            {
                int index = i;
                var button = new Button(() => { manager.UsePreset(index); Update(); }) { text = catalog[i].name, focusable = false };
                row.Add(button);
                presets.Add(button);
            }
        }

        private void BuildTabs()
        {
            foreach (var option in options)
            {
                string name = option.Tab;
                if (tabButtons.Exists(b => b.text == name)) continue;
                var button = new Button(() => Open(name)) { text = name, focusable = false };
                tabs.Add(button);
                tabButtons.Add(button);
            }
        }

        private void Open(string name)
        {
            tab = name;
            explain.text = "Point at an option to read what it does.";
            list.Clear();
            foreach (var option in options)
                if (option.Tab == tab) list.Add(Row(option));
            Update();
        }

        private VisualElement Row(Option option)
        {
            var row = new VisualElement();
            row.AddToClassList("option");
            row.Add(new Label(option.Name));
            row.Add(option.Steps != null ? Stepper(option) : Bar(option));
            row.RegisterCallback<PointerEnterEvent>(_ => explain.text = option.Hint);
            return row;
        }

        private VisualElement Stepper(Option option)
        {
            var box = new VisualElement();
            box.AddToClassList("stepper");
            var value = new Label();
            void Step(int by)
            {
                int count = option.Steps.Length;
                Change(option, ((int)option.Read(manager.Current) + by + count) % count);
            }
            box.Add(new Button(() => Step(-1)) { text = "<", focusable = false });
            box.Add(value);
            box.Add(new Button(() => Step(1)) { text = ">", focusable = false });
            option.Show = () => value.text = option.Steps[Mathf.Clamp((int)option.Read(manager.Current), 0, option.Steps.Length - 1)];
            return box;
        }

        private VisualElement Bar(Option option)
        {
            var box = new VisualElement();
            box.AddToClassList("sliderBox");
            var slider = new Slider(option.Low, option.High) { focusable = false };
            var value = new Label();
            slider.RegisterValueChangedCallback(change => Change(option, change.newValue));
            box.Add(slider);
            box.Add(value);
            option.Show = () =>
            {
                float now = option.Read(manager.Current);
                slider.SetValueWithoutNotify(now);
                value.text = option.Format(now);
            };
            return box;
        }

        private void Change(Option option, float value)
        {
            var next = manager.Current;
            option.Write(ref next, value);
            manager.Apply(next, false);
            Update();
        }

        private void Update()
        {
            foreach (var option in options)
                if (option.Tab == tab) option.Show?.Invoke();
            foreach (var button in tabButtons) button.EnableInClassList("chosen", button.text == tab);
            for (int i = 0; i < presets.Count; i++) presets[i].EnableInClassList("chosen", manager.Uses(i));
        }
    }
}
