using UnityEngine;

namespace Breakwater
{
    // Slate streets, oxblood tailoring and salt-stained brick under blue hour light.
    // The amber of a lit doorway and the flare of brake lights cut through the rain.
    internal static class Palette
    {
        public const int Ink = 0x10191f, Slate = 0x40525c, Brick = 0x844f41, Coat = 0x98603f,
            Ivory = 0xffe6bc, Mist = 0x8db5cb, Gold = 0xffb458, Red = 0xff4234, Cyan = 0x75eeef;
        public static Color Tint(int rgb, float alpha = 1) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(alpha * 255));
    }
}
