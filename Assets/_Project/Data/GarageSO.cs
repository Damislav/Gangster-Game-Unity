using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>Cars of the families: models, first cars, times, damage and every effect. All times are in seconds.</summary>
    [CreateAssetMenu(menuName = "Rossi/Garage")]
    public sealed class GarageSO : ScriptableObject
    {
        /// <summary>The cars one family owns when the evening begins.</summary>
        [Serializable]
        public struct Fleet
        {
            [Tooltip("Family, only for you to read.")] public string family;
            [Tooltip("Cars at the kerb at the start. They must also be in the list of models.")] public CarSO[] cars;
        }

        [Tooltip("Models for sale.")] public CarSO[] models;
        [Tooltip("First cars: Rossi, first rival, second rival.")] public Fleet[] starting;
        [Tooltip("Most cars per family."), Range(1, 8)] public int most = 3;

        [Header("Getting in and out"), Tooltip("Key poses of the body and the doors.")] public BoardingSO boarding;
        [Tooltip("Seconds to get in."), Min(.2f)] public float boardSeconds = 2.2f;
        [Tooltip("Seconds to get out."), Min(.2f)] public float leaveSeconds = 1.8f;
        [Tooltip("Seconds to jump out of a burning car."), Min(.1f)] public float hurrySeconds = .7f;
        [Tooltip("Trips shorter than this are walked, in metres."), Min(5.1f)] public float walkLimit = 26;
        [Tooltip("Friends this close to the car ride along, in metres."), Min(0)] public float joinReach = 18;
        [Tooltip("The driver waits this long for them."), Min(0)] public float waitSeconds = 6;

        [Header("Under fire"), Tooltip("The driver flees this long after the last shot."), Min(.1f)] public float fleeSeconds = 8;
        [Tooltip("Time to calm down after that."), Min(.1f)] public float calmSeconds = 5;
        [Tooltip("Metres a frightened driver weaves to each side."), Range(0, .4f)] public float nerves = .2f;
        [Tooltip("Chance to hit a standing car."), Range(0, 100)] public int hitPercent = 78;
        [Tooltip("What every metre per second of speed takes away from it."), Range(0, 10)] public int speedPercent = 3;
        [Tooltip("Damage of a bullet to the car, in percent of the damage to a person."), Range(0, 400)] public int shotPercent = 220;
        [Tooltip("Chance that a hit also wounds somebody inside."), Range(0, 100)] public int woundPercent = 12;
        [Tooltip("Chance that a passenger hits when shooting back."), Range(0, 100)] public int returnPercent = 30;
        [Tooltip("In a war armed guards shoot at enemy cars that pass this close to a door of their family, in metres. Zero: they never start it."), Range(0, 40)] public float postReach = 7;
        [Tooltip("Average seconds before the guards of a family open fire on another car."), Min(0)] public float postSeconds = 600;
        [Tooltip("Chance to hit another car from the window of the own car. The driver reaches half of it."), Range(0, 100)] public int chasePercent = 45;

        [Header("Damage"), Tooltip("Below this health the car limps."), Range(0, 100)] public int limpPercent = 35;
        [Tooltip("Share of its speed while limping."), Range(.1f, 1)] public float limpSpeed = .6f;
        [Tooltip("From the first flames to the explosion."), Min(.1f)] public float burnSeconds = 5;
        [Tooltip("From the explosion to the tow truck."), Min(1)] public float wreckSeconds = 60;
        [Tooltip("Reach of the explosion in metres."), Min(0)] public float blastRadius = 6;
        [Tooltip("Damage beside the car. It fades to the edge."), Min(0)] public int blastDamage = 70;
        [Tooltip("Police attention for whoever caused it."), Range(0, 100)] public int blastHeat = 10;
        [Tooltip("Dollars per point of health for a repair at the house."), Min(0)] public int repairPrice = 2;
        [Tooltip("Seconds per point when the car just stands at the house."), Min(.1f)] public float homeRepairSeconds = 4;
        [Tooltip("Metres from the house that still count as home."), Min(1)] public float homeReach = 30;
        [Tooltip("A car left in the middle of the road is brought home after this time."), Min(1)] public float strandSeconds = 60;

        [Header("Rivals"), Tooltip("Seconds between two looks into their garage."), Min(1)] public float rivalSeconds = 20;
        [Tooltip("Money a rival keeps when it buys or repairs a car."), Min(0)] public int rivalReserve = 500;

        [Header("What damage looks like"), Tooltip("Dented metal below this health."), Range(0, 100)] public int dentPercent = 70;
        [Tooltip("White steam from the radiator below this health."), Range(0, 100)] public int steamPercent = 60;
        [Tooltip("Black smoke from the engine below this health."), Range(0, 100)] public int smokePercent = 35;
        [Tooltip("One flat tyre below this health."), Range(0, 100)] public int flatPercent = 45;
        [Tooltip("Chance that a bullet breaks a window."), Range(0, 100)] public int glassPercent = 40;
        [Tooltip("Paint and chrome after the fire.")] public Material burnt;
        [Tooltip("Lenses of switched off lamps.")] public Material lampOff;
        [Tooltip("Tail lamps while braking.")] public Material brakeLamp;

        [Header("Effects"), Tooltip("Explosion with flash, fireball, smoke, sparks and dust.")] public GameObject blast;
        [Tooltip("One bullet on sheet metal.")] public ParticleSystem spark;
        [Tooltip("A breaking window.")] public ParticleSystem glass;
        [Tooltip("Body of a flying car part: rigidbody, box collider, mesh and a trail of smoke.")] public Rigidbody debris;
        [Tooltip("Decal of a bullet hole.")] public GameObject hole;
        [Tooltip("Decal of a short piece of tyre mark.")] public GameObject skid;
        [Tooltip("Decal of the burned street.")] public GameObject scorch;
        [Tooltip("Flying parts at the same time."), Range(8, 96)] public int mostDebris = 40;
        [Tooltip("Bullet holes at the same time."), Range(8, 128)] public int mostHoles = 64;
        [Tooltip("Pieces of tyre marks at the same time."), Range(16, 400)] public int mostSkids = 180;
        [Tooltip("Seconds until a flying part sinks away."), Min(2)] public float debrisSeconds = 22;
        [Tooltip("Seconds until tyre marks and burned ground fade."), Min(5)] public float markSeconds = 75;
        [Tooltip("Sideways or braking acceleration from which the tyres squeal, in metres per second squared."), Range(1, 12)] public float squeal = 3.4f;
        [Tooltip("Brightness of the flash at its peak."), Range(0, 6000)] public float flash = 1500;
    }
}
