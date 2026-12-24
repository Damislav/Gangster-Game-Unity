using Rossi.Bridge;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>The walls of every address. The map, the selection frame and the mouse all use the same outline, so a building is always chosen as a whole.</summary>
    public sealed partial class LittleItaly
    {
        [Header("Selection"), SerializeField, Tooltip("Frame round the chosen address and round the one under the mouse.")] private AddressFrame chosenFrame;
        [SerializeField, Tooltip("Fainter frame round the address under the mouse.")] private AddressFrame hoveredFrame;

        private bool picked;                        // an address is chosen and its card is open
        private Bounds[] estates;                    // walls and roof of every address, in the order of the marks

        /// <summary>Walls and roof of an address.</summary>
        internal Bounds Walls(int mark) => estates[mark];

        /// <summary>Middle of the roof of an address, where its name lies on the map.</summary>
        internal Vector3 Roof(int mark) => new(estates[mark].center.x, estates[mark].max.y, estates[mark].center.z);

        /// <summary>Whether the player has chosen an address.</summary>
        public bool Picked => picked;

        /// <summary>Close the card of the chosen address.</summary>
        public void Unpick()
        {
            if (!picked) return;
            picked = false;
            if (inspected >= 0) { inspected = -1; desiredDistance = 55; }
            hud.Invalidate();
        }

        // Measured once from what really stands there, so moving a house in the scene is enough.
        private void MeasureBuildings()
        {
            estates = new Bounds[Sim.Marks?.Length ?? Sim.Catalog.Length];
            for (int m = 0; m < estates.Length; m++) estates[m] = m < fronts.Length ? Business(fronts[m]) : House(shops[m - fronts.Length]);
        }

        // A box on the upper floors holds the real walls. Without one every renderer counts, and then a chimney or a flagpole makes the building larger.
        private static Bounds Business(Front front)
        {
            // The bounds of a collider are empty while its object is switched off.
            if (front.roof.TryGetComponent(out BoxCollider box) && box.bounds.size.y > 0) return Grounded(box.bounds);
            var parts = front.roof.GetComponentsInChildren<Renderer>(true);
            if (parts.Length == 0) return new Bounds(front.transform.position, Vector3.one);
            var walls = parts[0].bounds;
            foreach (var part in parts) walls.Encapsulate(part.bounds);
            return Grounded(walls);
        }

        private static Bounds House(ShopFront shop)
        {
            var body = shop.GetComponentInChildren<Collider>();
            return Grounded(body ? body.bounds : new Bounds(shop.transform.position, new Vector3(6, 10, 6)));
        }

        private static Bounds Grounded(Bounds walls)
        {
            walls.min = new Vector3(walls.min.x, 0, walls.min.z);
            return walls;
        }

        /// <summary>Address whose building is under a ray. On the map the ground round it counts as well.</summary>
        internal int BuildingAt(Ray ray)
        {
            int hit = AddressAt(ray);
            return hit >= 0 || !OnMap ? hit : Ground(ray);
        }

        // On the map the ink draws the outline. In the street a frame of light does.
        private void FrameBuildings()
        {
            if (!chosenFrame) return;
            int chosen = !OnMap && picked && Aim == MafiaSim.Core.Aim.Address ? Mark : -1, hovered = !OnMap && Hovered.Is(MafiaSim.Core.Aim.Address) ? Hovered.Who : -1;
            Frame(chosenFrame, chosen);
            if (hoveredFrame) Frame(hoveredFrame, hovered == chosen ? -1 : hovered);
        }

        private void Frame(AddressFrame frame, int mark)
        {
            if (mark < 0) frame.Hide();
            else frame.Show(estates[mark], lens.transform.position, LampPower);
        }
    }
}
