using Rossi.Data;
using UnityEngine;

namespace Rossi.Bridge
{
    /// <summary>Scene-side link between an independent shop and its simulation record.</summary>
    public sealed class ShopFront : MonoBehaviour
    {
        [Header("Address"), Tooltip("Name, keeper and character of this shop.")] public ShopSO shop;
        [Tooltip("Walkable entrance on the pavement.")] public Transform door;
        [Tooltip("Target for the map label.")] public Transform sign;
    }
}
