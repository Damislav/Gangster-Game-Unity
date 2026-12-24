using UnityEngine;

namespace Rossi.Data
{
    /// <summary>One kind of goods: grain, moonshine, tobacco and so on. Add an asset and list it in the economy to bring new goods into the city.</summary>
    [CreateAssetMenu(menuName = "Rossi/Goods")]
    public sealed class GoodSO : ScriptableObject
    {
        [Tooltip("Name in the interface.")] public string goodName;
        [Tooltip("What one unit is: barrel, sack, crate.")] public string unit = "crate";
        [Tooltip("Dollars for one unit from a wholesaler outside the district."), Min(0)] public int price = 8;
        [Tooltip("Illegal goods earn dirty money and police attention.")] public bool illegal;
        [Tooltip("Icon class in the interface, for example 'barrel'. The picture is UI/Icons/<name>.svg.")] public string icon = "crate";
        [Tooltip("Colour of its labels and flows.")] public Color tint = new(.79f, .64f, .35f);
    }
}
