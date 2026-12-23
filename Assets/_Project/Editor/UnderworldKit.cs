using MafiaSim.Core;
using Rossi.Data;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>Creates the job, shop and weapon catalog once. Values changed in the Inspector are kept on later runs.</summary>
    internal static class UnderworldKit
    {
        private const string Jobs = CityKit.Root + "Data/Jobs/", Shops = CityKit.Root + "Data/Shops/", Book = CityKit.Root + "Data/Underworld.asset", People = CityKit.Root + "Data/Neighbourhood.asset";

        internal static ShopSO Shop(string name) => AssetDatabase.LoadAssetAtPath<ShopSO>(Shops + name + ".asset");

        internal static void Author(GameConfigSO charter)
        {
            foreach (string folder in new[] { "Jobs", "Shops" })
                if (!AssetDatabase.IsValidFolder(CityKit.Root + "Data/" + folder)) AssetDatabase.CreateFolder(CityKit.Root + "Data", folder);
            Keepers();
            var jobs = Catalog();
            var book = AssetDatabase.LoadAssetAtPath<UnderworldSO>(Book);
            if (!book)
            {
                book = ScriptableObject.CreateInstance<UnderworldSO>();
                book.managers = new[] 
                {
                    "Assunta Greco, housekeeper", "Alfonso Rizzo, distiller", "Carlo Amato, grocer", "Dolly Marsh, hostess", "Bruno Ferrante, chef", "Walter Klein, dispatcher", "Thomas Doyle, desk sergeant", "Clare Moynihan, nursing sister"
                };
                AssetDatabase.CreateAsset(book, Book);
            }
            book.jobs = jobs;
            EditorUtility.SetDirty(book);
            if (!charter.underworld) charter.underworld = book;
            if (!charter.neighbourhood) charter.neighbourhood = Neighbourhood();
            Skills(charter);
            EditorUtility.SetDirty(charter);
            AssetDatabase.SaveAssets();
        }

        // Names, houses and habits of everybody who lives here. The defaults come from the class.
        private static NeighbourhoodSO Neighbourhood()
        {
            var people = AssetDatabase.LoadAssetAtPath<NeighbourhoodSO>(People);
            if (people) return people;
            people = ScriptableObject.CreateInstance<NeighbourhoodSO>();
            AssetDatabase.CreateAsset(people, People);
            return people;
        }

        // Soldiers saved before skills existed get them once: muscle, charm, nerve.
        private static void Skills(GameConfigSO charter)
        {
            int[,] talents = { { 6, 8, 8 }, { 5, 4, 6 }, { 3, 9, 6 }, { 6, 6, 7 }, { 9, 3, 8 } };
            for (int i = 0; i < charter.crew.Length; i++)
            {
                var person = charter.crew[i];
                if (person.muscle > 0) continue;
                (person.muscle, person.charm, person.nerve) = (talents[i % 5, 0], talents[i % 5, 1], talents[i % 5, 2]);
                charter.crew[i] = person;
            }
        }

        private static void Keepers()
        {
            Keeper("Tailor", MarkKind.Shop, "Conti Tailoring", "Aldo Conti", "tailor", 45, 20, 8);
            Keeper("Barber", MarkKind.Shop, "Barber Shop", "Pippo Serra", "barber", 35, 16, 3);
            Keeper("Bakery", MarkKind.Shop, "Gallo Bakery", "Rosa Gallo", "baker", 50, 22, 12);
            Keeper("Cigars", MarkKind.Smuggler, "Havana Cigars", "Lefty Cohen", "tobacconist", 70, 0, 14);
            Keeper("Butcher", MarkKind.Shop, "Macelleria", "Enzo Basile", "butcher", 65, 26, 9);
            Keeper("Pharmacy", MarkKind.Shop, "Farmacia", "Livio Vela", "pharmacist", 40, 22, 6);
            Keeper("Hardware", MarkKind.Shop, "Ferramenta", "Gus Ricci", "ironmonger", 55, 20, 11);
            Keeper("Cafe", MarkKind.Shop, "Caffe Napoli", "Mimi Esposito", "cafe owner", 30, 15, 7);
        }

        private static void Keeper(string file, MarkKind kind, string name, string keeper, string trade, int nerve, int fee, int look)
        {
            if (Shop(file)) return;
            var shop = ScriptableObject.CreateInstance<ShopSO>();
            (shop.kind, shop.shopName, shop.keeper, shop.trade, shop.nerve, shop.fee, shop.look) = (kind, name, keeper, trade, nerve, fee, look);
            AssetDatabase.CreateAsset(shop, Shops + file + ".asset");
        }

        // Order of numbers: chance, seconds, heat, witness.
        private static JobSO[] Catalog() => new[]
        {
            Job(JobKind.Threaten, JobTier.Basic, Skill.Charm, "threat", "Threaten", "Having a quiet word", "A quiet word about how easily shops burn. Adds a little fear.", 88, 4, 2, 10, fear: 22, respect: 1, tension: 3),
            Job(JobKind.BeatUp, JobTier.Basic, Skill.Muscle, "fist", "Beat up", "Throwing punches", "Fists only. The keeper will remember it.", 80, 6, 5, 30, fear: 34, respect: 1, tension: 6),
            Job(JobKind.Vandalize, JobTier.Basic, Skill.Muscle, "smash", "Smash the place", "Smashing the windows", "Break the windows and the stock. The place stays closed for a while.", 88, 6, 6, 45, fear: 30, closed: 20, respect: 1, tension: 8),
            Job(JobKind.Extort, JobTier.Basic, Skill.Charm, "collect", "Extort", "Talking about protection", "A frightened keeper starts to pay protection money to the family.", 92, 5, 3, 10, respect: 2, tension: 10),
            Job(JobKind.Bribe, JobTier.Basic, Skill.Charm, "cash", "Bribe", "Passing an envelope", "Money for silence. At the precinct the captain takes the envelope and forgets a report.", 100, 3, 0, 0, price: 30),
            Job(JobKind.Raid, JobTier.Serious, Skill.Nerve, "gun", "Raid", "Emptying the safe", "Walk in with guns and take the cash. Guards will shoot back. A rival's store may hold a gun.", 72, 8, 14, 70, fear: 25, payout: 70, closed: 25, respect: 3, tension: 15, gun: true),
            Job(JobKind.BreakKnees, JobTier.Serious, Skill.Muscle, "bat", "Break knees", "Swinging a bat", "A bat and a message nobody misunderstands.", 78, 7, 12, 55, fear: 50, respect: 2, tension: 12),
            Job(JobKind.Kidnap, JobTier.Serious, Skill.Nerve, "mask", "Kidnap", "Forcing the keeper out", "Take the keeper to our cellar. The relatives pay a ransom, or you make them talk first.", 66, 8, 16, 60, fear: 45, payout: 110, respect: 3, tension: 18, gun: true),
            Job(JobKind.Kill, JobTier.Extreme, Skill.Nerve, "skull", "Kill", "Drawing the gun", "One shot. Hits a rival soldier on guard first, otherwise the keeper. The whole street will fear us.", 70, 4, 24, 85, fear: 70, respect: 5, tension: 35, gun: true),
            Job(JobKind.Bomb, JobTier.Extreme, Skill.Nerve, "bomb", "Bomb", "Setting the clock", "Plant the cigar box and get clear. It wrecks the business and hurts everybody nearby, friends included.", 82, 6, 30, 100, fear: 60, closed: 75, respect: 5, tension: 40, bomb: true),
            Job(JobKind.Torch, JobTier.Extreme, Skill.Nerve, "flame", "Torch", "Pouring petrol", "Petrol through the door. All stock burns and the place stays closed.", 80, 8, 26, 90, fear: 55, closed: 55, respect: 4, tension: 30, petrol: true),
            Job(JobKind.Torture, JobTier.Extreme, Skill.Muscle, "chair", "Torture", "Asking questions in the cellar", "A captive tells us where the safe is and signs the shop over to our protection.", 85, 12, 28, 15, fear: 60, payout: 140, respect: 2, tension: 25),
            Job(JobKind.BuyGun, JobTier.Supply, Skill.Charm, "gun", "Buy a gun", "Counting out money", "Nobody sells these over the counter. The smuggler has only a few.", 100, 4, 1, 0, price: 240),
            Job(JobKind.BuyBomb, JobTier.Supply, Skill.Charm, "bomb", "Buy a bomb", "Holding a breath", "Six sticks and an alarm clock. One use.", 100, 4, 2, 0, price: 140),
            Job(JobKind.BuyPetrol, JobTier.Supply, Skill.Charm, "petrol", "Buy petrol", "Loading two cans", "Two cans, enough for one fire.", 100, 3, 0, 0, price: 25),
            Job(JobKind.RobArmoury, JobTier.Supply, Skill.Nerve, "armoury", "Rob the armoury", "Inside the precinct", "Steal police revolvers from the precinct. Two guns, or a cell.", 45, 10, 30, 0, payout: 2, respect: 6),
            Job(JobKind.Rescue, JobTier.Serious, Skill.Nerve, "unlock", "Rescue", "Breaking the lock", "Get our people out of a police cell or a rival cellar. Guards make it harder, and a failure at the precinct means a cell for you too.", 62, 7, 18, 60, respect: 4, tension: 15, gun: true),
            Job(JobKind.Protect, JobTier.Basic, Skill.Muscle, "guard", "Bodyguard", "Keeping close", "Stay two steps behind a friend and take on anybody who attacks.", 100, 1, 0, 0),
            Job(JobKind.Ambush, JobTier.Serious, Skill.Nerve, "truck", "Ambush", "Stopping the truck", "Wait beside the road, stop the delivery at gunpoint and take the load. There may be a gun under the crates.", 74, 4, 12, 45, respect: 2, tension: 14, gun: true),
            Job(JobKind.Talk, JobTier.Basic, Skill.Charm, "talk", "Talk", "Having a chat", "A friendly word. People know who saw us, what the rivals plan and where the guns are.", 75, 4, 0, 0)
        };

        // What the same job means when it is aimed at a man on the street.
        private static string OnPerson(JobKind kind) => kind switch
        {
            JobKind.Threaten => "A quiet word. A frightened soldier leaves his post and goes home. A brave one swings.",
            JobKind.BeatUp => "Fists against him, and against any friend who is close. A beaten man crawls home.",
            JobKind.BreakKnees => "Beat him down and make sure he stays in hospital for a long time.",
            JobKind.Kidnap => "Take him alive and walk him to our cellar. His family pays, unless they come for him first.",
            JobKind.Kill => "A gunfight in the street until one of them is dead. His family will want revenge.",
            JobKind.Protect => "Stay two steps behind him and take on anybody who attacks.",
            JobKind.Talk => "A few words on the corner. Even an enemy likes to talk, and a truce does not forbid it.",
            _ => ""
        };

        // First category of a new job in the picker. It can be changed on the asset afterwards.
        private static JobStyle Style(JobKind kind) => kind switch
        {
            JobKind.Talk or JobKind.Protect or JobKind.BuyPetrol => JobStyle.Legal,
            JobKind.Threaten or JobKind.Extort or JobKind.Bribe or JobKind.BuyGun or JobKind.BuyBomb => JobStyle.NonViolent,
            JobKind.BeatUp or JobKind.Vandalize or JobKind.BreakKnees or JobKind.Raid or JobKind.Ambush => JobStyle.MildViolent,
            _ => JobStyle.Extreme
        };

        private static JobSO Job(JobKind kind, JobTier tier, Skill skill, string icon, string title, string progress, string description, int chance, float seconds, int heat, int witness,
            int fear = 0, int price = 0, int payout = 0, float closed = 0, int respect = 0, int tension = 0, bool gun = false, bool bomb = false, bool petrol = false)
        {
            string path = Jobs + kind + ".asset";
            var job = AssetDatabase.LoadAssetAtPath<JobSO>(path);
            if (job && string.IsNullOrEmpty(job.onPerson) && OnPerson(kind) != "") { job.onPerson = OnPerson(kind); EditorUtility.SetDirty(job); }
            if (job) return job;
            job = ScriptableObject.CreateInstance<JobSO>();
            (job.kind, job.tier, job.skill, job.icon, job.title, job.progress, job.description) = (kind, tier, skill, icon, title, progress, description);
            job.onPerson = OnPerson(kind);
            job.style = Style(kind);
            (job.chance, job.seconds, job.heat, job.witness, job.fear, job.price, job.payout) = (chance, seconds, heat, witness, fear, price, payout);
            (job.closedSeconds, job.respect, job.tension, job.needsGun, job.needsBomb, job.needsPetrol) = (closed, respect, tension, gun, bomb, petrol);
            AssetDatabase.CreateAsset(job, path);
            return job;
        }
    }
}
