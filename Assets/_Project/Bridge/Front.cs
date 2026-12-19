using Rossi.Data;
using UnityEngine;

namespace Rossi.Bridge
{
    /// <summary>Scene-side link between an editable shop prefab and its simulation record.</summary>
    public sealed class Front : MonoBehaviour
    {
        [Header("District"), Tooltip("The recipe and name used by this property.")]
        public BuildingArchetypeSO recipe;
        [Tooltip("Walkable entrance on the pavement.")] public Transform door;
        [Tooltip("Upper floors hidden when viewing the interior.")] public GameObject roof;
        [Tooltip("Target for the tactical map label.")] public Transform sign;
        [Tooltip("Highlight shown while inspecting the property.")] public GameObject highlight;
    }
}
