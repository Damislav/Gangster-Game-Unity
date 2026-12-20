using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>One job a soldier can be given, with its risk, its cost and the equipment it needs.</summary>
    [CreateAssetMenu(menuName = "Rossi/Job")]
    public sealed class JobSO : ScriptableObject
    {
        [Header("Job"), Tooltip("Which rule in the simulation this entry tunes.")] public JobKind kind;
        [Tooltip("Short name on the job board.")] public string title;
        [Tooltip("What happens, in one or two sentences."), TextArea(2, 4)] public string description;
        [Tooltip("Shown while the soldier works, followed by the address.")] public string progress;
        [Tooltip("Column on the job board.")] public JobTier tier;
        [Tooltip("Class name of the icon in tokens.uss.")] public string icon;
        [Header("Odds"), Tooltip("Skill that improves the odds.")] public Skill skill;
        [Tooltip("Success in percent for an average soldier. 100 never fails."), Range(0, 100)] public int chance = 80;
        [Tooltip("Seconds of work at the door."), Min(.1f)] public float seconds = 5;
        [Header("Risk"), Tooltip("Police attention. A failed job causes half."), Range(0, 100)] public int heat = 2;
        [Tooltip("Chance in percent that somebody runs for a telephone."), Range(0, 100)] public int witness = 10;
        [Tooltip("Tension with the family that owns or protects the address."), Range(0, 100)] public int tension;
        [Header("Equipment"), Tooltip("At least one soldier on the job must carry a gun.")] public bool needsGun;
        [Tooltip("Uses up one bomb.")] public bool needsBomb;
        [Tooltip("Uses up one load of petrol.")] public bool needsPetrol;
        [Tooltip("Dollars, taken from dirty money first."), Min(0)] public int price;
        [Header("Result"), Tooltip("Fear added to the keeper."), Range(0, 100)] public int fear;
        [Tooltip("Dirty dollars gained. For the armoury robbery this is the number of guns."), Min(0)] public int payout;
        [Tooltip("Seconds the address stays closed."), Min(0)] public float closedSeconds;
        [Tooltip("Respect gained."), Min(0)] public int respect;
    }
}
