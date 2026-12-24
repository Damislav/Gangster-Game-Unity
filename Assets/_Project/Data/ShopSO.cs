using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>An independent address on the street: a shop or a tenement to extort, or the smuggler's back room.</summary>
    [CreateAssetMenu(menuName = "Rossi/Shop")]
    public sealed class ShopSO : ScriptableObject
    {
        [Header("Address"), Tooltip("A shop or a tenement pays protection. The smuggler sells weapons.")] public MarkKind kind = MarkKind.Shop;
        [Tooltip("Name on the map.")] public string shopName;
        [Tooltip("The person behind the counter, or the landlord.")] public string keeper;
        [Tooltip("What this person does, for example baker.")] public string trade;
        [Tooltip("Clothes of the keeper, 0 to 14."), Range(0, 14)] public int look;
        [Header("Building"), Tooltip("Business on the ground floor. Empty for a house with flats only.")] public TradeSO business;
        [Tooltip("Flats above the shop. 0 for a warehouse, a garage or a single-storey shop."), Min(0)] public int flats = 6;
        [Header("Character"), Tooltip("Fear the keeper can take before giving in."), Range(0, 100)] public int nerve = 40;
        [Tooltip("Protection money on every collection day."), Min(0)] public int fee = 16;
        [Tooltip("Family that already collects here when the game starts: 0 is Rossi, 1 and 2 are the rivals, -1 is nobody."), Range(-1, 2)] public int protector = -1;
    }
}
