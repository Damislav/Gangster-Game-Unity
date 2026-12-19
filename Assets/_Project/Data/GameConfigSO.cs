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
        [Tooltip("Warm monochrome photograph for the roster.")] public Texture2D portrait;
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
        [Header("Territory"), Tooltip("Distillery family")] public string stillFamily="Vitale";
        [Tooltip("Restaurant family")] public string diningFamily="Moretti";
        [Range(0,100),Tooltip("Attack frequency and risk tolerance")] public int stillAggression=80;
        [Range(0,100),Tooltip("Attack frequency and risk tolerance")] public int diningAggression=25;
        [Min(1),Tooltip("Paid once per attempted takeover")] public int takeoverFee=65;
        [Range(0,100),Tooltip("Police attention per operation")] public int takeoverHeat=12;
        [Min(1),Tooltip("Seconds after first arrival until the contest resolves")] public int takeoverSeconds=16;
        [Min(1),Tooltip("Seconds in hospital")] public int recoverySeconds=35;
        [Range(1,4),Tooltip("Businesses required to win")] public int territoryGoal=3;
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
    }
}
