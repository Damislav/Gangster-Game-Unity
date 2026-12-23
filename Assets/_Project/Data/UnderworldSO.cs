using UnityEngine;

namespace Rossi.Data
{
    /// <summary>The job catalog, the weapon market and the rules of fear.</summary>
    [CreateAssetMenu(menuName = "Rossi/Underworld")]
    public sealed class UnderworldSO : ScriptableObject
    {
        [Header("Jobs"), Tooltip("One entry per job, in the order of the JobKind list.")] public JobSO[] jobs;
        [Tooltip("Managers of the district businesses, in site order. Write name, comma, trade.")] public string[] managers;
        [Tooltip("Clothes of those managers, 0 to 14, in the same order.")] public int[] managerLooks = { 12, 11, 6, 10, 9, 13, 8, 7 };
        [Header("Weapons"), Tooltip("Guns at the start: Rossi, then the two rivals.")] public int[] startingGuns = { 2, 3, 2 };
        [Tooltip("Guns the smuggler has at most."), Min(0)] public int smugglerGuns = 2;
        [Tooltip("Seconds until the smuggler finds another gun."), Min(1)] public float restockSeconds = 150;
        [Header("Rivals"), Tooltip("Seconds between two job decisions of a rival family. Lower is harder."), Min(1)] public float rivalSeconds = 9;
        [Header("Protection"), Tooltip("Trade cycles between collection days."), Min(1)] public int collectionCycles = 5;
        [Tooltip("Fear lost per trade cycle. Remind your customers now and then."), Min(0)] public int fearDecay = 1;
        [Tooltip("Nerve of the managers of family businesses."), Range(0, 100)] public int managerNerve = 55;
        [Tooltip("Protection paid by a frightened manager of another family."), Min(0)] public int managerFee = 14;
        [Header("People"), Tooltip("Seconds until a ransom is paid."), Min(1)] public float ransomSeconds = 25;
        [Tooltip("Seconds until a beaten keeper is fit again."), Min(1)] public float healSeconds = 30;
        [Tooltip("Seconds until somebody takes over a dead keeper's shop."), Min(1)] public float mournSeconds = 80;
        [Tooltip("Seconds a bribed keeper stays loyal."), Min(1)] public float bribeSeconds = 120;
        [Header("Soldiers as targets"), Tooltip("Most a family pays for one of its soldiers."), Min(0)] public int personRansom = 160;
        [Tooltip("Seconds a family looks for revenge after its people were hurt."), Min(1)] public float grudgeSeconds = 90;
        [Tooltip("Extra seconds in hospital with broken knees."), Min(0)] public float kneeSeconds = 45;
        [Tooltip("Seconds before a surprised victim hits back."), Min(0)] public float surpriseSeconds = .7f;
        [Tooltip("Chance that an unarmed man without friends raises his hands in front of a gun."), Range(0, 100)] public int surrenderPercent = 65;
        [Tooltip("Health in percent at which a beaten man gives up."), Range(1, 95)] public int beatenHealth = 50;
        [Tooltip("Health in percent at which a defensive attacker runs."), Range(0, 95)] public int retreatPercent = 30;
        [Tooltip("Metres within which friends come to help."), Min(0)] public float rallyReach = 11;
        [Tooltip("Metres from which a gunman opens fire in the street."), Min(1.1f)] public float gunReach = 8.5f;
        [Header("Deliveries"), Tooltip("Metres at which a man with a gun stops a truck."), Min(.5f)] public float ambushReach = 3;
        [Tooltip("Dirty dollars per stolen load."), Min(0)] public int cargoValue = 24;
        [Tooltip("Chance of a gun under the crates."), Range(0, 100)] public int cargoGunPercent = 18;
        [Header("Explosives"), Tooltip("Seconds between planting and the explosion."), Min(1)] public float fuseSeconds = 6;
        [Tooltip("Metres around the door in which people are hurt."), Min(0)] public float blastRadius = 7;
        [Tooltip("Damage to everyone in that area."), Range(0, 100)] public int blastDamage = 70;
        [Header("Odds"), Tooltip("Percent per skill point above or below 5.")] public int skillPercent = 4;
        [Tooltip("Percent per helper at the door.")] public int helperPercent = 12;
        [Tooltip("Percent lost per guard on duty.")] public int guardPercent = 18;
        [Tooltip("Damage when a dangerous job goes wrong."), Range(0, 100)] public int woundDamage = 35;
    }
}
