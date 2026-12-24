using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>Recipe and income at one kind of district location.</summary>
    [CreateAssetMenu(menuName = "Rossi/Building")]
    public sealed class BuildingArchetypeSO : ScriptableObject
    {
        [Header("Business"), Tooltip("Service offered by this site.")]
        public Site kind;
        [Tooltip("Name shown on the district map.")]
        public string businessName;
        [Tooltip("One unit is consumed per staffed cycle.")]
        public Goods consumes;
        [Tooltip("Goods shipped out of this business.")]
        public Goods produces;
        [Tooltip("What this business needs and makes when the goods economy is on. It replaces the two fields above.")] public TradeSO trade;
        [Header("Economy"), Min(1), Tooltip("Maximum units in each store room.")]
        public int capacity = 18;
        [Min(0), Tooltip("Units made in a successful production cycle.")]
        public int units;
        [Min(0), Tooltip("Gross receipts held until collection.")]
        public int revenue;
        [Range(0,100), Tooltip("Heat per sale. A positive value also marks receipts as dirty.")]
        public int suspicion;
        [Min(0), Tooltip("Maximum dirty dollars a completed legal sale can conceal.")]
        public int washLimit;
    }
}
