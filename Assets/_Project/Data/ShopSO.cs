using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>An independent address on the street: a shop to extort, or the smuggler's back room.</summary>
    [CreateAssetMenu(menuName = "Rossi/Shop")]
    public sealed class ShopSO : ScriptableObject
    {
        [Header("Address"), Tooltip("A shop pays protection. The smuggler sells weapons.")] public MarkKind kind = MarkKind.Shop;
        [Tooltip("Name on the map.")] public string shopName;
        [Tooltip("The person behind the counter.")] public string keeper;
        [Tooltip("Clothes of the keeper, 0 to 14."), Range(0, 14)] public int look;
        [Header("Character"), Tooltip("Fear the keeper can take before giving in."), Range(0, 100)] public int nerve = 40;
        [Tooltip("Protection money on every collection day."), Min(0)] public int fee = 16;
    }
}
