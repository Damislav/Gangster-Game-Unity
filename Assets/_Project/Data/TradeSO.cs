using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>What a business does: goods in, goods and money out. Every speakeasy, bakery or casino points at one of these.</summary>
    [CreateAssetMenu(menuName = "Rossi/Trade")]
    public sealed class TradeSO : ScriptableObject
    {
        /// <summary>A number of units of one kind of goods.</summary>
        [Serializable]
        public struct Amount
        {
            [Tooltip("Kind of goods.")] public GoodSO good;
            [Tooltip("Units for one round of work."), Min(1)] public int units;
        }

        [Tooltip("Name in the interface, for example Bakery.")] public string tradeName;
        [Header("Goods"), Tooltip("Used up by one round of work. Without them the business stands still.")] public Amount[] needs;
        [Tooltip("Made by one round of work and sold to other businesses.")] public Amount[] makes;
        [Tooltip("Most units of each kind in the store room."), Min(1)] public int capacity = 12;
        [Header("Work"), Tooltip("Seconds for one round of work."), Min(.5f)] public float seconds = 8;
        [Tooltip("Dollars from the guests for one round of work."), Min(0)] public int income = 12;
        [Tooltip("The income is dirty money.")] public bool illegal;
        [Tooltip("Police attention for one round of work."), Range(0, 100)] public int heat;
        [Tooltip("Most dirty dollars one round of work can wash."), Min(0)] public int wash;
    }
}
