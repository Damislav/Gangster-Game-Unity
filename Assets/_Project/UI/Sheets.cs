using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Paper screens: the family ledger, police files and the controls card.</summary>
    internal sealed class Sheets
    {
        private static readonly string[,] controls =
        {
            { "Give a job: portrait, job, then a marked target", "Three left clicks" }, { "Keep the job for the next target", "Shift + click" },
            { "Cancel the job, close a menu", "Right click, Esc" }, { "Talk, threaten or attack anybody, jobs for a place", "Right click on it" },
            { "Choose a soldier, add or remove one", "Left click, Shift" }, { "Choose several soldiers", "Drag a box" }, { "Everybody, or the next one", "Ctrl+A,  Tab" },
            { "Fly to a soldier", "Double click portrait" }, { "Walk there in a loose group", "Right click on the street" }, { "Witnesses against us", "Eye beside the heat" },
            { "Move the camera, turn", "W A S D,  Q E" }, { "Zoom, God mode", "Mouse wheel,  M" }, { "Pause, or choose a speed", "Space, 1 to 4" },
            { "Job bar, or the full board", "J,  Shift+J" }, { "Take over, or run a business", "T,  F" }, { "Guard, or collect the till", "G,  C" },
            { "Cover, line, flank", "Z,  X,  V" }, { "Shelter behind cars, or crates", "U,  K" }, { "Stop a running witness", "R" }, { "Send the wounded to hospital", "H" },
            { "Watch the fight", "B" }, { "Sit-down, or ledger", "P,  L" }, { "Police file", "I" }
        };

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Texture2D[] photos;
        private readonly VisualElement ledger, dossier, help, headshot;
        private readonly Label title, summary, bribeText, bailText, upgradeTitle, upgradeText, fileName, fileRole, stamp;
        private readonly Label[] accounts, street, facts;
        private readonly Button bribe, bail, upgrade, close;

        /// <summary>Whether the personnel file is open.</summary>
        internal bool File { get; private set; }
        /// <summary>Whether the controls card is open.</summary>
        internal bool Help { get; private set; }

        internal Sheets(LittleItaly game, VisualElement root, Texture2D[] photos, Action refresh, Action settings)
        {
            this.game = game;
            this.photos = photos;
            sim = game.Sim;
            Button On(string name, Action action)
            {
                var button = root.Q<Button>(name);
                button.focusable = false;
                button.clicked += action;
                button.clicked += refresh;
                return button;
            }
            ledger = root.Q("modal"); dossier = root.Q("dossier"); help = root.Q("help"); headshot = root.Q("headshot");
            title = root.Q<Label>("title"); summary = root.Q<Label>("summary");
            bribeText = root.Q<Label>("bribeText"); bailText = root.Q<Label>("bailText");
            upgradeTitle = root.Q<Label>("upgradeTitle"); upgradeText = root.Q<Label>("upgradeText");
            fileName = root.Q<Label>("fileName"); fileRole = root.Q<Label>("fileRole"); stamp = root.Q<Label>("stamp");
            accounts = Entries(root.Q("accounts"), "Clean cash", "Dirty money", "Washed", "Goal at midnight", "Seized by police", "Shipments");
            street = Entries(root.Q("losses"), "Police captain", "Booked", "In hospital", "Buried", "Patrols sent", "Compound");
            facts = Entries(root.Q("fileRows"), "Born", "Known for", "Skills", "Address", "Health", "Loyalty", "Arrests");
            var card = Entries(root.Q("helpRows"), Column(0));
            for (int i = 0; i < card.Length; i++) card[i].text = controls[i, 1];
            bribe = On("bribe", () => sim.Bribe());
            bail = On("bail", Bail);
            upgrade = On("upgrade", game.Upgrade);
            close = On("close", game.ToggleLedger);
            On("ledgerSettings", settings);
            On("restart", () => SceneManager.LoadScene(game.gameObject.scene.buildIndex));
            On("quit", Quit);
            On("fileClose", ToggleFile);
            On("helpClose", ToggleHelp);
        }

        internal void ToggleFile() { File = !File; Help = false; }
        internal void ToggleHelp() { Help = !Help; File = false; }

        /// <summary>Close the small sheets. Returns false when none was open.</summary>
        internal bool Dismiss()
        {
            if (!File && !Help) return false;
            File = Help = false;
            return true;
        }

        internal void Refresh(bool books)
        {
            if (books || game.Talking) File = Help = false;
            Show(ledger, books);
            Show(dossier, File);
            Show(help, Help);
            if (books) Ledger();
            if (File) Dossier();
        }

        private static void Show(VisualElement sheet, bool open) => sheet.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

        private static string[] Column(int index)
        {
            var names = new string[controls.GetLength(0)];
            for (int i = 0; i < names.Length; i++) names[i] = controls[i, index];
            return names;
        }

        private static Label[] Entries(VisualElement parent, params string[] names) => Array.ConvertAll(names, name =>
        {
            var row = new VisualElement();
            row.AddToClassList("entry");
            row.Add(new Label(name));
            var value = new Label();
            row.Add(value);
            parent.Add(row);
            return value;
        });

        // ---------------------------------------------------------------- ledger
        private void Ledger()
        {
            var family = sim.Ledger;
            bool live = sim.Result == Outcome.Playing;
            title.text = sim.Result switch
            {
                Outcome.Established => "The family is established",
                Outcome.Outmaneuvered => sim.War.Names[sim.Wins(1) ? 1 : 2] + " took Little Italy",
                Outcome.Deadline => "Midnight. The debt is due",
                Outcome.Seized => "The law closed in",
                _ => "The Rossi ledger"
            };
            summary.text = live ? $"Hold {sim.War.Required} businesses and wash ${sim.Rules.Goal} before midnight. The street waits while the books are open."
                : sim.Result == Outcome.Established ? "The debt is paid and the street knows our name." : "The books are closed for tonight. Start again and play it differently.";
            accounts[0].text = "$" + family.Clean;
            accounts[1].text = "$" + family.Dirty;
            accounts[2].text = "$" + family.Washed;
            accounts[3].text = "$" + sim.Rules.Goal;
            accounts[4].text = "$" + family.Confiscated;
            accounts[5].text = sim.Deliveries.ToString();
            int booked = Count(Condition.Booked);
            street[0].text = family.Captain.ToString();
            street[1].text = booked.ToString();
            street[2].text = Count(Condition.Recovering).ToString();
            bool services = sim.Emergency != null;
            street[3].text = services ? sim.Deaths[0].ToString() : "0";
            street[4].text = services ? sim.Patrol.Trips.ToString() : "0";
            var levels = game.charter.compound;
            int tier = Mathf.Clamp(family.CompoundTier, 1, levels.Length);
            street[5].text = levels[tier - 1].title;
            bribeText.text = "$" + sim.Rules.BribeCost;
            bailText.text = "$" + sim.Rules.Bail;
            bribe.SetEnabled(live && family.Heat > 0 && (sim.Jobs == null ? family.Clean : sim.Purse(0)) >= sim.Rules.BribeCost);
            bail.SetEnabled(live && booked > 0 && family.Clean >= sim.Rules.Bail);
            bool more = services && tier < levels.Length;
            upgradeTitle.text = more ? "Build: " + levels[tier].title : "The compound is complete";
            upgradeText.text = more ? "$" + levels[tier].cost : "";
            upgrade.SetEnabled(live && more && family.Clean >= levels[tier].cost);
            close.style.display = live ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private int Count(Condition condition)
        {
            int count = 0;
            for (int i = 0; i < sim.PlayerCount; i++) if (sim.Crew[i].Condition == condition) count++;
            return count;
        }

        private void Bail()
        {
            for (int i = 0; i < sim.PlayerCount; i++) if (sim.PostBail(i)) return;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- personnel file
        private void Dossier()
        {
            var person = sim.Crew[game.Member];
            headshot.style.backgroundImage = photos[game.Member];
            fileName.text = person.Name;
            fileRole.text = person.Role.ToUpperInvariant() + ", ROSSI FAMILY";
            facts[0].text = person.BirthYear.ToString();
            facts[1].text = person.Traits;
            facts[2].text = string.IsNullOrEmpty(person.Abilities) || person.Abilities == "None" ? person.Role : person.Abilities;
            facts[3].text = sim.Catalog[person.Home].Name;
            facts[4].text = person.Health + " of 100";
            facts[5].text = person.Loyalty + " of 100";
            facts[6].text = person.Arrests.ToString();
            stamp.text = person.Condition switch { Condition.Booked => "IN CUSTODY", Condition.Recovering => "HOSPITAL", Condition.Held => "MISSING", _ => person.Arrests > 0 ? "KNOWN" : "AT LARGE" };
        }
    }
}
