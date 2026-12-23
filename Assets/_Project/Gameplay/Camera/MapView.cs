using MafiaSim.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>God mode, the territory map seen from above: flying up to it, and the target every job board and order refers to.</summary>
    public sealed partial class LittleItaly
    {
        private const float MapHaste = 2.6f, WheelHaste = 8;    // how fast the camera follows a flight and the wheel
        private const float DeskShift = 1.5f, JobShift = 7, BarShift = 1.5f;        // metres the map moves up for the order dock, for an open job board and for the job bar

        private bool flying;
        private Vector3 streetFocus;
        private float streetDistance = 45, streetYaw, lifted;
        private bool raised;
        private MaterialPropertyBlock hostile;

        /// <summary>0 on the street, 1 on the finished territory map.</summary>
        public float Map => territory ? territory.Blend : 0;
        /// <summary>Whether the map has replaced the street view.</summary>
        public bool OnMap => Map > .5f;
        /// <summary>Address under the mouse on the map, or -1.</summary>
        public int Pointed { get; internal set; } = -1;
        /// <summary>What the next job points at.</summary>
        public Aim Aim { get; private set; }
        /// <summary>Targeted soldier or truck. Only meaningful when the aim is not an address.</summary>
        public int Who { get; private set; } = -1;

        private float Farthest => territory ? territory.Farthest : 155;

        // ---------------------------------------------------------------- flight
        /// <summary>Rise to God mode, or return to the street.</summary>
        public void ToggleMap()
        {
            if (!territory || Talking) return;
            bool up = territory.BlendAt(desiredDistance) < .5f;
            if (up)
            {
                (streetFocus, streetDistance) = (destination, Min(desiredDistance, 60));
                destination = Desk;
                desiredDistance = territory.Overview;
            }
            else (destination, desiredDistance) = (streetFocus, streetDistance);
            inspected = -1;
            streetFight = false;
            flying = true;
            hud.Invalidate();
        }

        /// <summary>Leave the map and land beside a point.</summary>
        public void Land(Vector3 at, float metres)
        {
            LookAt(at);
            desiredDistance = metres;
            flying = true;
        }

        // Middle of the district, moved so that the panels leave room for it.
        private Vector3 Desk => Quaternion.Euler(0, raised ? targetYaw : Lengthwise, 0) * Vector3.back * DeskShift;

        // The district is longer than wide, like the screen. The map always lies along the avenue, on the side closest to the last view.
        private float Lengthwise => Abs(DeltaAngle(targetYaw, 90)) < 90 ? 90 : -90;

        // Turn to the map when the camera rises above the roofs, by key or by wheel, and back to the old view when it lands.
        private void TurnMap()
        {
            bool up = territory && !Talking && territory.BlendAt(desiredDistance) > .5f;
            if (up == raised) return;
            raised = up;
            bool lengthwise = Abs(DeltaAngle(targetYaw, Lengthwise)) < .5f;
            if (up && !lengthwise) (streetYaw, targetYaw) = (targetYaw, Lengthwise);
            else if (!up && lengthwise) targetYaw = streetYaw;          // a view that chose its own angle keeps it
        }

        // An open job board covers the lower edge, so the whole map slides up.
        private Vector3 Lift(float dt)
        {
            lifted = Lerp(lifted, hud.JobsOpen ? JobShift * Map : hud.Field is { BarOpen: true } ? BarShift * Map : 0, 1 - Exp(-dt * 7));
            return Quaternion.Euler(0, yaw, 0) * Vector3.back * lifted;
        }

        // Zoom towards the mouse, like a hand that pulls the map closer. Zooming out returns to the middle.
        private void Wheel(float turn, Ray ray)
        {
            flying = false;
            float before = desiredDistance;
            desiredDistance = Clamp(desiredDistance * Pow(.84f, Sign(turn)), Nearest, Farthest);
            if (desiredDistance > 40) streetFight = false;
            float change = desiredDistance / before;
            if (change < 1 && before > EyeLevel && OnGround(ray, out var at)) destination = Vector3.Lerp(destination, new Vector3(at.x, 0, at.z), 1 - change);
            else if (change > 1 && territory) destination = Vector3.Lerp(destination, Desk, .45f * territory.BlendAt(desiredDistance));
        }

        private static bool OnGround(Ray ray, out Vector3 at)
        {
            bool hit = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float depth);
            at = hit ? ray.GetPoint(depth) : default;
            return hit;
        }

        private int Ground(Ray ray) => territory && OnGround(ray, out var at) ? territory.At(at) : -1;

        // ---------------------------------------------------------------- targets
        /// <summary>Aim the next job at a soldier of any family.</summary>
        public void ChoosePerson(int person)
        {
            Aim = Aim.Person;
            Who = person;
            hud.Invalidate();
        }

        /// <summary>Aim the next job at a delivery truck.</summary>
        public void ChooseTruck(int truck)
        {
            Aim = Aim.Truck;
            Who = truck;
            hud.Invalidate();
        }

        /// <summary>Aim the next job at a civilian.</summary>
        public void ChooseResident(int resident)
        {
            Aim = Aim.Resident;
            Who = resident;
            hud.Invalidate();
        }

        /// <summary>Street position of a freight truck.</summary>
        public Vector3 TruckAt(int truck) => vehicles[truck].position;

        /// <summary>Name of the current target.</summary>
        public string TargetName => Aim switch
        {
            Aim.Person => Sim.Crew[Who].Nickname,
            Aim.Resident => Sim.Residents[Who].Name,
            Aim.Truck => "the delivery for " + Sim.Catalog[Sim.Trucks[Who].Destination].Name,
            _ => Sim.PlaceName(Mark)
        };

        // ---------------------------------------------------------------- one job board for every kind of target
        /// <summary>First reason why a soldier cannot do a job to the current target, or None.</summary>
        public Obstacle Check(int member, JobKind kind) => Check(member, kind, Chosen);

        /// <summary>Chance of success against the current target in percent.</summary>
        public int Odds(int member, JobKind kind, int helpers) => Odds(member, kind, helpers, Chosen);

        private Obstacle Begin(int member, JobKind kind) => Aim switch
        {
            Aim.Person => Sim.StartJobOn(member, kind, Who),
            Aim.Truck => kind == JobKind.Ambush ? Sim.StartAmbush(member, Who) : Obstacle.WrongPlace,
            Aim.Resident => Sim.StartJobOnResident(member, kind, Who),
            _ => Sim.StartJob(member, kind, Mark)
        };

        private string Sent(int leader, JobKind kind)
        {
            string name = Sim.Crew[leader].Nickname;
            return Aim switch
            {
                Aim.Person or Aim.Resident when kind == JobKind.Talk => name + " is going to talk to " + TargetName + ".",
                Aim.Person or Aim.Resident when kind == JobKind.Threaten => name + " is going to have a word with " + TargetName + ".",
                Aim.Resident when kind == JobKind.Bribe => name + " is going to pay off " + TargetName + ".",
                Aim.Person => kind == JobKind.Protect ? name + " stays close to " + TargetName + "." : name + " is going after " + TargetName + ".",
                Aim.Resident => name + " is going after " + TargetName + ".",
                Aim.Truck => name + " waits for " + TargetName + ".",
                _ => name + " is on the way to " + TargetName + "."
            };
        }

        // The ring under a targeted rival is red, so he is never confused with our own people.
        private void MarkTarget(int i)
        {
            bool aimed = Aim == Aim.Person && Who == i;
            if (rings[i].activeSelf == aimed) return;
            rings[i].SetActive(aimed);
            if (!aimed) return;
            hostile ??= new MaterialPropertyBlock();
            hostile.SetColor("_BaseColor", new Color(.8f, .08f, .05f));
            hostile.SetColor("_EmissiveColor", new Color(1, .09f, .05f) * LampPower * .5f);
            rings[i].GetComponentInChildren<Renderer>(true).SetPropertyBlock(hostile);
        }
    }
}
