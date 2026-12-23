using System;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>One named position at a district business, taken by a tenant who lives nearby.</summary>
    [Serializable]
    public struct StaffPost
    {
        [Tooltip("Kind of business.")] public Site site;
        [Tooltip("What this person does there.")] public string trade;
    }

    /// <summary>Everybody who lives in the district: names, trades, houses, walking and what people do when they see a crime.</summary>
    [CreateAssetMenu(menuName = "Rossi/Neighbourhood")]
    public sealed class NeighbourhoodSO : ScriptableObject
    {
        [Header("Names"), Tooltip("First names of women.")] public string[] women = NeighbourRules.DefaultWomen;
        [Tooltip("First names of men.")] public string[] men = NeighbourRules.DefaultMen;
        [Tooltip("Family names. Full names never repeat.")] public string[] surnames = NeighbourRules.DefaultSurnames;
        [Tooltip("Trades of women without a post at a business.")] public string[] womenTrades = NeighbourRules.DefaultWomenTrades;
        [Tooltip("Trades of men without a post at a business.")] public string[] menTrades = NeighbourRules.DefaultMenTrades;
        [Tooltip("Year of the city.")] public int year = 1931;
        [Tooltip("Birth year of the oldest person.")] public int oldestBirth = 1864;
        [Tooltip("Birth year of the youngest person. Only adults live in the simulation.")] public int youngestBirth = 1912;
        [Tooltip("Named employees of the businesses.")] public StaffPost[] staff =
        {
            new() { site = Site.Grocery, trade = "shop assistant" }, new() { site = Site.Speakeasy, trade = "barman" }, new() { site = Site.Speakeasy, trade = "coat check" },
            new() { site = Site.Restaurant, trade = "waiter" }, new() { site = Site.Restaurant, trade = "dishwasher" }, new() { site = Site.Distillery, trade = "still hand" }, new() { site = Site.Warehouse, trade = "loader" }
        };

        [Header("Houses"), Tooltip("Tenants per house, fewest and most.")] public Vector2Int tenants = new(2, 4);
        [Tooltip("Distance between avenue centres and between cross street centres in metres.")] public Vector2 grid = new(44, 53.3f);
        [Tooltip("Avenues from west to east. The middle one is Mulberry Street at x = 0.")] public string[] avenues = { "Centre Street", "Baxter Street", "Mulberry Street", "Mott Street", "Elizabeth Street" };
        [Tooltip("Cross streets from south to north. The middle one runs through z = 0.")] public string[] crossStreets = { "Canal Street", "Hester Street", "Grand Street", "Broome Street", "Kenmare Street" };
        [Tooltip("Footprints with a side shorter than this are sheds, not houses."), Min(1)] public float smallestFront = 4;

        [Header("Walking"), Tooltip("Different street bodies. Never two people with the same body outdoors. Keep it equal to the size of the crowd."), Min(2)] public int bodies = 30;
        [Tooltip("Share of street bodies that stay round Mulberry Street."), Range(0, 100)] public int centralPercent = 67;
        [Tooltip("Walking line from the street centre in metres."), Min(5)] public float walkLine = 6.42f;
        [Tooltip("Walking speed range in metres per second.")] public Vector2 pace = new(1.15f, 1.6f);
        [Tooltip("Running speed in metres per second."), Min(.1f)] public float flight = 3.7f;
        [Tooltip("Share of the walking speed left after a beating."), Range(.1f, 1)] public float limp = .55f;
        [Tooltip("Chance of crossing at a corner."), Range(0, 100)] public int crossPercent = 42;
        [Tooltip("Seconds of a walk, shortest and longest.")] public Vector2 strollSeconds = new(80, 240);
        [Tooltip("Seconds indoors before going out again."), Min(1)] public float restSeconds = 60;
        [Tooltip("Seconds people keep running after a fright."), Min(0)] public float panicSeconds = 12;
        [Tooltip("Metres at which gunfire starts a panic."), Min(0)] public float hearing = 26;

        [Header("Jobs on civilians"), Tooltip("Damage of a beating."), Range(0, 100)] public int beatingDamage = 55;
        [Tooltip("Seconds on the pavement after a beating."), Min(.1f)] public float downSeconds = 8;
        [Tooltip("Seconds until a beaten person is well."), Min(1)] public float healSeconds = 60;
        [Tooltip("Seconds in hospital with broken knees."), Min(1)] public float wardSeconds = 120;
        [Tooltip("Dollars the relatives pay."), Min(0)] public int ransom = 60;
        [Tooltip("Seconds until they have the money."), Min(1)] public float ransomSeconds = 50;
        [Tooltip("Chance that a victim runs when a soldier gets rough."), Range(0, 100)] public int runPercent = 45;
        [Tooltip("Share of people brave enough to hit back after a failed job."), Range(0, 100)] public int swingPercent = 30;
        [Tooltip("Damage of that blow."), Range(0, 100)] public int swingDamage = 10;
        [Tooltip("Metres from which a soldier talks, hits, grabs and shoots.")] public Vector4 reach = new(1.1f, .85f, 1.8f, 5);
        [Tooltip("Seconds a soldier waits at a closed door."), Min(1)] public float knockSeconds = 45;

        [Header("Fear and testimony"), Tooltip("Fear everybody starts with."), Range(0, 100)] public int startFear = 15;
        [Tooltip("Fear at which a person sees nothing and says nothing."), Range(1, 101)] public int blindFear = 70;
        [Tooltip("Fear every keeper gains when a civilian is murdered."), Range(0, 100)] public int murderFear = 12;
        [Tooltip("Metres from which a crime is seen."), Min(1)] public float eyesight = 34;
        [Tooltip("Chance per trade cycle that a witness who never reached a telephone tells the police anyway."), Range(0, 100)] public int gossipPercent = 3;
        [Tooltip("Seconds until the same person has another rumour."), Min(0)] public float rumourSeconds = 60;
        [Tooltip("Slower heat decay per open case, in percent."), Min(0)] public int heatPercent = 15;
        [Tooltip("Longer sentences per open case, in percent."), Min(0)] public int sentencePercent = 15;
        [Tooltip("Higher bail per open case, in percent."), Min(0)] public int bailPercent = 20;
        [Tooltip("More open cases than this make nothing worse."), Min(0)] public int mostCases = 5;
        [Header("Rivals"), Tooltip("Chance per decision that a rival family deals with a witness."), Range(0, 100)] public int silencePercent = 20;
        [Tooltip("Chance that it sends a gun instead of an envelope or a threat."), Range(0, 100)] public int silenceKillPercent = 10;
    }
}
