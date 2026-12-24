using UnityEngine;

namespace Rossi.Data
{
    /// <summary>All goods of the district, and the rules of buying and selling them.</summary>
    [CreateAssetMenu(menuName = "Rossi/Economy")]
    public sealed class EconomySO : ScriptableObject
    {
        [Tooltip("Every kind of goods in the city.")] public GoodSO[] goods;
        [Header("Prices"), Tooltip("What a business in the district asks, in percent of the wholesaler's price. Goods of the own family are free."), Range(1, 100)] public int localPercent = 75;
        [Tooltip("Share of its sales a protected maker hands to the family that collects there, in percent."), Range(0, 100)] public int protectorPercent = 30;
        [Tooltip("Stolen goods that fit in no store room of the family are sold for this share of the full price, in percent."), Range(0, 100)] public int fencePercent = 50;
        [Header("Hand carts"), Tooltip("Units on one hand cart. Carts help out where no truck comes in time."), Min(1)] public int cartUnits = 2;
        [Tooltip("Seconds a cart needs from a supplier in the district."), Min(.5f)] public float cartSeconds = 35;
        [Tooltip("Seconds a cart needs from the wholesaler outside the district."), Min(.5f)] public float wholesaleSeconds = 55;
    }
}
