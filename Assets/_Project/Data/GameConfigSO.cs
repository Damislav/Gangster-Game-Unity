using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>The family's editable starting roster.</summary>
    [Serializable]
    public struct CrewProfile
    {
        [Tooltip("Full period name.")] public string name;
        [Tooltip("Name used on the command cards.")] public string nickname;
        [Tooltip("Specialty shown in the roster.")] public string role;
        [Tooltip("Personal habits.")] public string traits;
        [Tooltip("Skills shown on the dossier.")] public string abilities;
        [Tooltip("Year of birth.")] public int born;
        [Tooltip("Street speed in metres per second."), Min(.1f)] public float pace;
        [Tooltip("Initial health."), Range(1,100)] public int health;
        [Tooltip("Starting loyalty."), Range(0,100)] public int loyalty;
        [Tooltip("Violence, 1 to 10."), Range(1,10)] public int muscle;
        [Tooltip("Persuasion, 1 to 10."), Range(1,10)] public int charm;
        [Tooltip("Cool blood, 1 to 10."), Range(1,10)] public int nerve;
        [Tooltip("Warm monochrome photograph for the roster.")] public Texture2D portrait;
    }

    /// <summary>One level of the family compound.</summary>
    [Serializable]
    public struct CompoundLevel
    {
        [Tooltip("Name shown in the ledger.")] public string title;
        [Tooltip("Clean dollars paid to reach this level."), Min(0)] public int cost;
        [Tooltip("Hospital time compared with a rowhouse, in percent."), Range(1,100)] public int recoveryPercent;
        [Tooltip("Extra police attention lost per trade cycle."), Min(0)] public int extraDecay;
    }

    /// <summary>Authoritative tuning values for the Little Italy charter.</summary>
    [CreateAssetMenu(menuName="Rossi/District charter")]
    public sealed class GameConfigSO : ScriptableObject
    {
        [Header("Charter"), Tooltip("Legal dollars in the vault at the start."), Min(0)] public int startingCash=300;
        [Tooltip("Net proceeds to wash before midnight."), Min(1)] public int target=550;
        [Tooltip("Simulation seconds until midnight."), Min(1)] public int deadline=600;
        [Tooltip("Time of day when the charter begins."), Range(0,23)] public int startHour=18;
        [Tooltip("Fixed simulation steps per second."), Range(5,60)] public int frequency=20;
        [Tooltip("Speed when the scene opens. Use 0, 1, 2, 4 or 8.")] public int initialSpeed=0;
        [Tooltip("Starting members of the Rossi family.")] public CrewProfile[] crew;
        [Tooltip("Names of the rival soldiers, first the distillery family and then the restaurant family. The first word is the name used on the street. The third soldier of every family wears a dress.")]
        public string[] rivals={"Carlo Vitale","Santo Grasso","Gemma Vitale","Renzo Falco","Tullio Neri","Fausto Moretti","Ugo Barone","Bianca Moretti","Leo Sartori","Ezio Monti"};
        [Header("Territory"), Tooltip("Distillery family")] public string stillFamily="Vitale";
        [Tooltip("Restaurant family")] public string diningFamily="Moretti";
        [Range(0,100),Tooltip("Attack frequency and risk tolerance")] public int stillAggression=80;
        [Range(0,100),Tooltip("Attack frequency and risk tolerance")] public int diningAggression=25;
        [Min(1),Tooltip("Paid once per attempted takeover")] public int takeoverFee=65;
        [Range(0,100),Tooltip("Police attention per operation")] public int takeoverHeat=12;
        [Min(1),Tooltip("Seconds after first arrival until the contest resolves")] public int takeoverSeconds=16;
        [Min(1),Tooltip("Seconds in hospital")] public int recoverySeconds=35;
        [Range(1,4),Tooltip("Businesses required to win")] public int territoryGoal=3;
        [Header("Humanoid"),Tooltip("PuppetMaster humanoid and target animator")] public GameObject puppet;
        [Header("1931 wardrobe"),Tooltip("Look number per crew member, ordered by family")] public int[] appearances={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14};
        [Tooltip("Wool and hat dyes")] public Color[] wool={new(.95f,.91f,.86f),new(.82f,.91f,1),new(.79f,.95f,.9f),new(.86f,.76f,.73f),new(.83f,.86f,.9f)};
        [Tooltip("Hair shades")] public Color[] hair={new(.78f,.69f,.62f),new(.92f,.72f,.59f),new(.9f,.74f,.72f),new(.82f,.84f,.87f)};
        [Range(0,1.5f)] public float clothMotion=1;
        [Range(0,1.5f)] public float hairMotion=1;
        [Tooltip("Clips for standing, walking, fighting and falling, with their measurements.")] public MotionSO motion;
        [Header("Ballistics"),Range(100,650)] public float muzzleVelocity=305;
        [Range(.01f,.16f)] public float dispersion=.063f;
        [Header("Firefight"),Tooltip("Base seconds between shots"),Min(.1f)] public float shotSeconds=1.35f;
        [Tooltip("Base damage per shot"),Range(1,100)] public int shotDamage=17;
        [Tooltip("Damage blocked by cover in percent"),Range(0,90)] public int coverReduction=55;
        [Tooltip("Average seconds before a fighter looks for another position. Zero keeps everybody at the first place."),Min(0)] public float moveSeconds=3.2f;
        [Tooltip("Quick shots before a pause behind cover."),Range(1,6)] public int burstShots=3;
        [Tooltip("Running speed between two positions in metres per second."),Min(.5f)] public float dashPace=4.4f;
        [Tooltip("Walking speed with a raised gun."),Min(.2f)] public float advancePace=1.5f;
        [Tooltip("Health in percent below which fighters slow down and careful ones stay behind cover."),Range(0,100)] public int hurtPercent=45;
        [Header("Fists"),Tooltip("Seconds between two blows."),Min(.1f)] public float punchSeconds=.75f;
        [Tooltip("Damage of a blow. Half of the soldier's muscle is added."),Range(0,60)] public int punchDamage=6;
        [Tooltip("Reach in metres."),Min(.4f)] public float punchReach = 1.25f;
        [Header("Sit-down"),Tooltip("Truce length in seconds. Alliances last twice as long."),Min(1)] public int peaceSeconds=90;
        [Tooltip("Payment before adding tension"),Min(1)] public int tribute=60;
        [Tooltip("Cost to ease tensions"),Min(1)] public int gift=35;
        [Header("Freight and trade"), Tooltip("Seconds between trade cycles."),Min(1)] public int cycle=8;
        [Tooltip("Portion of dirty proceeds received after laundering."),Range(1,100)] public int washPercent=80;
        [Tooltip("Cargo units in a full truck."),Min(1)] public int truckCapacity=4;
        [Tooltip("Freight speed in metres per second."),Min(.1f)] public float truckSpeed=5;
        [Header("Law"), Tooltip("Heat lost per trade cycle."),Min(0)] public int decay=3;
        [Tooltip("Heat needed to start a witness report."),Range(1,100)] public int threshold=65;
        [Tooltip("Seconds to reach a phone."),Min(1)] public int witness=6;
        [Tooltip("Seconds to dispatch a report."),Min(1)] public int dispatch=5;
        [Tooltip("Seconds for a squad to arrive."),Min(1)] public int raid=10;
        [Tooltip("Seconds held after arrest."),Min(1)] public int sentence=55;
        [Tooltip("Clean cost to cancel a police report."),Min(1)] public int bribe=95;
        [Tooltip("Attention removed with a payment."),Min(1)] public int bribeEffect=40;
        [Tooltip("Clean cost to release one soldier."),Min(1)] public int bail=120;
        [Header("Witnesses"),Tooltip("Running speed of a witness in metres per second."),Min(.1f)] public float witnessPace=2.6f;
        [Tooltip("Seconds on the telephone before the precinct has the story."),Min(.1f)] public float callSeconds=4;
        [Tooltip("Witnesses avoid telephones closer than this to the shooting, in metres."),Min(0)] public float phoneSafety=10;
        [Tooltip("Distance at which a soldier can stop a witness."),Min(.2f)] public float hushReach=1.5f;
        [Tooltip("Clean dollars in the envelope. Without them the soldier uses threats."),Min(0)] public int hushMoney=25;
        [Tooltip("Police attention caused by threats."),Range(0,100)] public int hushHeat=5;
        [Tooltip("Police attention for the attacker after a report. The owner receives half."),Range(0,100)] public int reportHeat=14;
        [Tooltip("Patrol car speed in metres per second."),Min(.1f)] public float patrolSpeed=10;
        [Tooltip("Seconds officers need to break up a fight."),Min(.1f)] public float arrestSeconds=3;
        [Header("Wounded"),Tooltip("Seconds until an untreated soldier dies."),Min(1)] public int bleedSeconds=60;
        [Tooltip("Ambulance speed in metres per second."),Min(.1f)] public float ambulanceSpeed=10;
        [Tooltip("Seconds paramedics need beside a patient."),Min(.1f)] public float stretcherSeconds=4;
        [Tooltip("Seconds until a replacement arrives after a death."),Min(1)] public int recruitSeconds=45;
        [Tooltip("Names for replacements.")] public string[] recruits={"Sal Greco","Rita Conti","Carmine Russo","Pia Lombardi","Gino Ferraro","Dante Marino","Rocco Bellini","Tess Amato","Luca Serra","Bruno Costa","Nina Valenti","Aurelio Riva"};
        [Header("Underworld"),Tooltip("Jobs, weapons and protection. Without it every soldier is armed and jobs are off.")] public UnderworldSO underworld;
        [Tooltip("Named people of the district. Empty means the default neighbourhood.")] public NeighbourhoodSO neighbourhood;
        [Header("Goods and cars"),Tooltip("Goods and trades of every business. Without it each site keeps its simple recipe.")] public EconomySO economy;
        [Tooltip("Cars of the families. Without it everybody walks.")] public GarageSO garage;
        [Header("Compound"),Tooltip("Levels of the family compound. The first is the starting level.")] public CompoundLevel[] compound=
        {
            new(){title="Rowhouse",cost=0,recoveryPercent=100},
            new(){title="Walled block",cost=220,recoveryPercent=60,extraDecay=1},
            new(){title="Rossi estate",cost=480,recoveryPercent=35,extraDecay=2}
        };
    }
}
