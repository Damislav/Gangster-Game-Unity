using MafiaSim.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Finds people, trucks and houses under the mouse, and our soldiers inside a box.</summary>
    public sealed partial class LittleItaly
    {
        [Header("Picking"), SerializeField, Tooltip("How far beside a body a click still counts, as a share of the screen height."), Range(0, .05f)] private float pickReach = .016f;
        [SerializeField, Tooltip("Smallest size of a body for the mouse, as a share of the screen height."), Range(.01f, .08f)] private float pickSize = .03f;

        private const float BodyHeight = 1.84f, BodyWidth = .62f;       // from shoes to hat, and across the shoulders, in metres
        private const float TruckHalf = 2.2f;       // metres from the middle of a truck to its bumpers
        private const float CarHalf = 1.9f;         // the same for a passenger car
        private const float RoadSide = 7.6f;        // metres from the street centre to the house fronts

        /// <summary>Where a soldier stands, or where the body lies.</summary>
        internal Vector3 Feet(int member) => Lying(member) && motionRigs[member] != null ? motionRigs[member].Chest : models[member].position;

        private bool Lying(int member) => Sim.Crew[member].Condition == Condition.Recovering;

        // Pixels per metre at a distance from the camera.
        private float Metre(float depth) => Screen.height / (2 * Tan(lens.fieldOfView * .5f * Deg2Rad) * depth);

        /// <summary>Screen box of somebody who stands or lies at a point, in pixels from the bottom left. False behind the camera.</summary>
        internal bool Outline(Vector3 feet, bool lying, out Rect box, out float depth)
        {
            Vector3 low = lens.WorldToScreenPoint(feet), high = lens.WorldToScreenPoint(feet + Vector3.up * (lying ? .4f : BodyHeight));
            box = default;
            depth = low.z;
            if (low.z <= .1f || high.z <= .1f) return false;
            float metre = Metre(depth), least = Screen.height * pickSize;
            float width = Max(least, metre * (lying ? 1.5f : BodyWidth)), tall = Max(least, Abs(high.y - low.y) + metre * .24f);
            box = new Rect((low.x + high.x - width) * .5f, (low.y + high.y - tall) * .5f, width, tall);
            return true;
        }

        /// <summary>Screen box of a soldier. On the map that is the portrait, because portraits make room for each other.</summary>
        internal bool Outline(int member, out Rect box, out float depth)
        {
            depth = 0;
            if (OnMap) return hud.Field.TokenBox(member, out box);
            box = default;
            return models[member].gameObject.activeSelf && Outline(Feet(member), Lying(member), out box, out depth);
        }

        /// <summary>Screen box of a soldier or a civilian. False for everything else and for people out of sight.</summary>
        internal bool Outline(Target target, out Rect box)
        {
            box = default;
            if (target.Is(Aim.Person)) return Outline(target.Who, out box, out _);
            return target.Is(Aim.Resident) && !OnMap && crowd && crowd.TryResident(target.Who, out var feet) &&
                Outline(feet, Sim.Residents[target.Who].Place == Whereabouts.Down, out box, out _);
        }

        // Pixels between the mouse and a body. Zero means the mouse is on it.
        private static float Miss(Rect box, Vector2 pointer)
        {
            float x = Max(Max(box.xMin - pointer.x, pointer.x - box.xMax), 0), y = Max(Max(box.yMin - pointer.y, pointer.y - box.yMax), 0);
            return Sqrt(x * x + y * y);
        }

        // Best soldier in a range of the roster. A body under the mouse beats one beside it, and the one in front beats the one behind.
        private int PickSoldier(Vector2 pointer, int from, int to, out float miss)
        {
            int pick = -1;
            float best = float.MaxValue;
            miss = float.MaxValue;
            for (int i = from; i < to; i++)
            {
                if (!Outline(i, out var box, out float depth)) continue;
                float pixels = Miss(box, pointer);
                if (pixels > Screen.height * pickReach) continue;
                float score = pixels * 1000 + depth;
                if (score >= best) continue;
                best = score;
                miss = pixels;
                pick = i;
            }
            return pick;
        }

        // The person under the mouse. Our own people win unless the mouse is clearly on somebody else.
        // With a job armed, whoever under the mouse can take the job wins, so our own man in front does not hide the shopkeeper behind him.
        private Target PickPerson(Vector2 pointer)
        {
            int ours = PickSoldier(pointer, 0, selected.Length, out float near);
            int rival = PickSoldier(pointer, selected.Length, models.Length, out float other);
            var civilian = crowd && Sim.Residents != null ? new Target(Aim.Resident, crowd.Pick(lens, pointer, Screen.height * pickReach)) : default;
            bool onCivilian = Outline(civilian, out var box) && Miss(box, pointer) <= 0;
            if (Aiming)
            {
                if (ours >= 0 && near <= 0 && Suits(new Target(Aim.Person, ours))) return new Target(Aim.Person, ours);
                if (rival >= 0 && other <= 0 && Suits(new Target(Aim.Person, rival))) return new Target(Aim.Person, rival);
                if (onCivilian && Suits(civilian)) return civilian;
            }
            if (ours >= 0 && near <= 0) return new Target(Aim.Person, ours);
            if (rival >= 0 && other <= 0) return new Target(Aim.Person, rival);
            if (onCivilian) return civilian;
            if (ours >= 0) return new Target(Aim.Person, ours);
            return rival >= 0 ? new Target(Aim.Person, rival) : civilian;
        }

        private Target PickTruck(Vector2 pointer)
        {
            int pick = -1;
            float best = float.MaxValue;
            for (int t = 0; Sim.Jobs != null && t < Sim.Trucks.Length; t++)
            {
                if (Sim.Trucks[t].Load < 1) continue;
                var pixel = lens.WorldToScreenPoint(vehicles[t].position + Vector3.up * 1.2f);
                if (pixel.z <= 0 || pixel.z >= best || Vector2.Distance(pointer, pixel) > Max(Screen.height * pickSize, TruckHalf * Metre(pixel.z))) continue;
                best = pixel.z;
                pick = t;
            }
            return new Target(Aim.Truck, pick);
        }

        /// <summary>Middle of a car on the street.</summary>
        internal Vector3 CarAt(int car)
        {
            var at = Sim.CarMotion(car).Location;
            return new Vector3(at.X, 0, at.Z);
        }

        /// <summary>The family car under the mouse, or -1. On the map the cars have marks of their own.</summary>
        internal int PickCar(Vector2 pointer)
        {
            int pick = -1;
            float best = float.MaxValue;
            for (int c = 0; Sim.Cars != null && !OnMap && c < Sim.Cars.Length; c++)
            {
                if (Sim.Cars[c].Family != 0) continue;              // rivals do not lend us their keys
                var pixel = lens.WorldToScreenPoint(CarAt(c) + Vector3.up * .9f);
                if (pixel.z <= 0 || pixel.z >= best || Vector2.Distance(pointer, pixel) > Max(Screen.height * pickSize, CarHalf * Metre(pixel.z))) continue;
                best = pixel.z;
                pick = c;
            }
            return pick;
        }

        private Target PickHouse(Vector2 pointer)
        {
            var ray = lens.ScreenPointToRay(pointer);
            // The streets belong to nobody, so a click there is a walking order even on the map.
            bool road = OnGround(ray, out var at) && (Abs(at.x) < RoadSide || crossStreet && Abs(at.z) < RoadSide);
            return new Target(Aim.Address, AddressAt(ray) is var hit && hit >= 0 ? hit : !OnMap || road ? -1 : Ground(ray));
        }

        /// <summary>
        /// What a click at a screen position would mean: a label or portrait on the map, else a person, a truck or a house.
        /// While a job is armed a possible target beats an impossible one that stands in front of it.
        /// </summary>
        internal Target TargetAt(Vector2 pointer)
        {
            if (hud.Under(pointer, out var label) == Surface.Label) return label;
            var person = OnMap ? default : PickPerson(pointer);
            if (Suits(person)) return person;
            var truck = OnMap ? default : PickTruck(pointer);
            if (Suits(truck) && (Aiming || !person.Any)) return truck;
            if (!Aiming && person.Any) return person;
            var house = PickHouse(pointer);
            return Suits(house) ? house : person.Any ? person : truck.Any ? truck : house;
        }

        private bool Suits(Target target) => target.Any && (!Aiming || Judge(ArmedJob, target).Possible);

        // ---------------------------------------------------------------- box
        /// <summary>Whether the body of a soldier touches a box on the screen.</summary>
        internal bool Touches(int member, Rect area) => Sim.Crew[member].Condition == Condition.Active && Outline(member, out var body, out _) && area.Overlaps(body);

        /// <summary>Select every soldier of ours who touches a box. An empty box lets everybody go. Returns how many were touched.</summary>
        internal int SelectBox(Rect area, bool additive)
        {
            int count = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                if (!Touches(i, area)) continue;
                if (count == 0 && !additive) System.Array.Clear(selected, 0, selected.Length);
                if (count++ == 0) Member = i;
                selected[i] = true;
            }
            if (count > 0) Regrouped();
            else if (!additive) ClearSelection();
            return count;
        }
    }
}
