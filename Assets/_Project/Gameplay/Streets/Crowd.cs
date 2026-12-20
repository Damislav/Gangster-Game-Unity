using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// People of Little Italy. They walk round the blocks, cross on green and run from gunfire.
    /// When the simulation needs a witness, the nearest passer-by takes the part.
    /// </summary>
    public sealed class Crowd : MonoBehaviour
    {
        [Header("People"), SerializeField, Tooltip("Pedestrians at full density."), Range(0, 60)] private int population = 30;
        [SerializeField, Tooltip("Walking speed range in metres per second.")] private Vector2 pace = new(1.15f, 1.6f);
        [SerializeField, Tooltip("Running speed in metres per second.")] private float flight = 3.7f;
        [SerializeField, Tooltip("Distance at which gunfire starts a panic.")] private float hearing = 26;
        [SerializeField, Tooltip("Cloth moves on people closer than this to the camera focus.")] private float tailoring = 24;
        [Header("Streets"), SerializeField, Tooltip("Distance between avenue centres and between cross street centres.")] private Vector2 grid = new(44, 53.3f);
        [SerializeField, Tooltip("Walking line from the street centre in metres.")] private float walkLine = 6.42f;
        [SerializeField, Tooltip("Sidewalk height in metres.")] private float kerbHeight = .135f;
        [SerializeField, Tooltip("District signal plan.")] private TrafficSignals signals;

        private enum Step { Walk, Wait, Cross }

        // One walker stands near one corner of one block. Moves always lead to a neighbouring corner.
        private struct Walker
        {
            internal int BlockX, BlockZ, SideX, SideZ, Witness;
            internal Step Step;
            internal bool AlongX;
            internal float Pace, Drift, Panic;
            internal Vector3 Goal;
        }

        private LittleItaly city;
        private Pedestrian[] people;
        private Walker[] walkers;
        private int[] witnessOf;                    // pedestrian playing the witness of each site, or -1
        private int active;
        private const int Near = 2;                 // blocks from the centre that have walkers

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(TrafficSignals plan) => signals = plan;

        internal void Open(LittleItaly director, Workshop art, Wardrobe wardrobe)
        {
            city = director;
            people = new Pedestrian[population];
            walkers = new Walker[population];
            witnessOf = new int[city.Sim.Witnesses?.Length ?? 0];
            System.Array.Fill(witnessOf, -1);
            for (int i = 0; i < population; i++)
            {
                people[i] = new Pedestrian(transform, city.charter, i, art, wardrobe);
                ref var w = ref walkers[i];
                // Two thirds live on Mulberry Street, where the player spends most of the evening.
                w.BlockX = i % 3 < 2 ? i % 2 - 1 : Random.Range(-Near, Near);
                w.BlockZ = i % 3 < 2 ? i / 2 % 2 - 1 : Random.Range(-Near, Near);
                w.SideX = i % 3 < 2 ? (w.BlockX < 0 ? 1 : -1) : Random.value < .5f ? -1 : 1;
                w.SideZ = Random.value < .5f ? -1 : 1;
                w.Pace = Random.Range(pace.x, pace.y);
                w.Drift = Random.Range(-.16f, .16f);
                w.Witness = -1;
                var from = Corner(w);
                w.SideZ = -w.SideZ;
                w.Goal = Corner(w);
                people[i].Root.position = Vector3.Lerp(from, w.Goal, Random.value);
            }
            SetDensity(1);
        }

        private void OnDestroy()
        {
            if (people == null) return;
            foreach (var person in people) person.Dispose();
        }

        /// <summary>Use a share of the pool.</summary>
        public void SetDensity(float share)
        {
            if (people == null) return;
            active = Mathf.RoundToInt(population * Mathf.Clamp01(share));
            for (int i = 0; i < population; i++) people[i].Root.gameObject.SetActive(i < active);
        }

        private Vector3 Corner(in Walker w)
        {
            float x = (w.BlockX + .5f) * grid.x + w.SideX * (grid.x / 2 - walkLine - w.Drift);
            float z = (w.BlockZ + .5f) * grid.y + w.SideZ * (grid.y / 2 - walkLine - w.Drift);
            return new Vector3(x, kerbHeight, z);
        }

        /// <summary>Report people on the roadway, so cars wait for them.</summary>
        public void Announce(RoadUsers users)
        {
            for (int i = 0; i < active; i++)
                if (walkers[i].Step == Step.Cross || walkers[i].Witness >= 0) users.Add(people[i].Root.position, .5f);
        }

        internal void Walk(DistrictSimulation sim, float dt, bool near)
        {
            if (dt <= 0) return;
            if (sim.Emergency != null) CastWitnesses(sim);
            for (int i = 0; i < active; i++)
            {
                ref var w = ref walkers[i];
                var body = people[i].Root;
                var before = body.position;
                if (w.Witness >= 0) Testify(sim, ref w, body, dt);
                else
                {
                    Listen(sim, ref w, before);
                    Stroll(ref w, body, dt);
                }
                people[i].Animate(body.position - before, dt, near && (body.position - city.focus).sqrMagnitude < tailoring * tailoring);
            }
        }

        // ---------------------------------------------------------------- everyday walking
        private void Stroll(ref Walker w, Transform body, float dt)
        {
            if (w.Panic > 0) w.Panic -= dt;
            if (w.Step == Step.Wait)
            {
                bool alongStreet = w.AlongX;
                if (w.Panic > 0) Choose(ref w, false);                      // nobody waits for a green light under fire
                else if (signals.SafeToCross(alongStreet)) w.Step = Step.Cross;
                else return;
            }
            float speed = w.Panic > 0 ? flight : w.Pace;
            var at = body.position;
            var next = Vector3.MoveTowards(at, w.Goal, speed * dt);
            // The roadway lies one kerb below the sidewalk.
            float ground = w.Step == Step.Cross && OnRoadway(next) ? .01f : kerbHeight;
            next.y = Mathf.MoveTowards(at.y, ground, dt * .9f);
            var heading = new Vector3(w.Goal.x - at.x, 0, w.Goal.z - at.z);
            if (heading.sqrMagnitude > .01f)
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(heading), dt * 300);
            body.position = next;
            if (heading.sqrMagnitude < .02f) Choose(ref w, w.Panic <= 0);
        }

        private bool OnRoadway(Vector3 p)
        {
            float x = Mathf.Abs(Mathf.Repeat(p.x + grid.x / 2, grid.x) - grid.x / 2), z = Mathf.Abs(Mathf.Repeat(p.z + grid.y / 2, grid.y) - grid.y / 2);
            return Mathf.Min(x, z) < 5.3f;
        }

        // At a corner: usually carry on round the block, sometimes cross to the next one.
        private void Choose(ref Walker w, bool mayCross)
        {
            w.AlongX = Random.value < .5f;
            w.Step = Step.Walk;
            if (mayCross && Random.value < .42f)
            {
                int next = w.AlongX ? w.BlockX + w.SideX : w.BlockZ + w.SideZ;
                if (next is >= -Near and < Near)
                {
                    if (w.AlongX) { w.BlockX = next; w.SideX = -w.SideX; }
                    else { w.BlockZ = next; w.SideZ = -w.SideZ; }
                    w.Goal = Corner(w);
                    w.Step = Step.Wait;
                    return;
                }
            }
            // Mulberry Street is the long side, so turning into it is the more likely choice.
            if (Random.value < .6f) w.SideZ = -w.SideZ;
            else w.SideX = -w.SideX;
            w.Goal = Corner(w);
        }

        // ---------------------------------------------------------------- gunfire
        private void Listen(DistrictSimulation sim, ref Walker w, Vector3 at)
        {
            if (w.Panic > 0 || w.Step == Step.Cross) return;
            for (int s = 0; s < sim.Catalog.Length; s++)
            {
                if (sim.Challenger[s] < 0 || sim.Strength(s, true) == 0 || sim.Strength(s, false) == 0) continue;
                var door = sim.Catalog[s].Door;
                float dx = at.x - door.X, dz = at.z - door.Z;
                if (dx * dx + dz * dz > hearing * hearing) continue;
                w.Panic = Random.Range(9f, 15f);
                // Run to whichever end of this sidewalk is further from the shooting.
                bool towards = (w.Goal.x - at.x) * dx + (w.Goal.z - at.z) * dz < 0;
                if (!towards) return;
                if (Mathf.Abs(w.Goal.x - at.x) > Mathf.Abs(w.Goal.z - at.z)) w.SideX = -w.SideX;
                else w.SideZ = -w.SideZ;
                w.Step = Step.Walk;
                w.Goal = Corner(w);
                return;
            }
        }

        /// <summary>An explosion or a killing: everyone nearby runs.</summary>
        public void Scare(Vector3 from, float reach)
        {
            for (int i = 0; i < active; i++)
                if ((people[i].Root.position - from).sqrMagnitude < reach * reach && walkers[i].Step != Step.Cross) walkers[i].Panic = Random.Range(8f, 14f);
        }

        private void CastWitnesses(DistrictSimulation sim)
        {
            for (int s = 0; s < witnessOf.Length; s++)
            {
                var state = sim.Witnesses[s].State;
                bool needed = state is WitnessState.Running or WitnessState.Calling;
                if (needed && witnessOf[s] < 0)
                {
                    int pick = Nearest(sim.Witnesses[s].Location);
                    if (pick < 0) continue;
                    witnessOf[s] = pick;
                    walkers[pick].Witness = s;
                }
                else if (!needed && witnessOf[s] >= 0)
                {
                    ref var w = ref walkers[witnessOf[s]];
                    w.Witness = -1;
                    w.Panic = 12;
                    w.Step = Step.Walk;
                    Rejoin(ref w, people[witnessOf[s]].Root.position);
                    witnessOf[s] = -1;
                }
            }
        }

        private int Nearest(Point to)
        {
            int best = -1;
            float shortest = float.MaxValue;
            for (int i = 0; i < active; i++)
            {
                if (walkers[i].Witness >= 0) continue;
                var p = people[i].Root.position;
                float d = (p.x - to.X) * (p.x - to.X) + (p.z - to.Z) * (p.z - to.Z);
                if (d < shortest) { shortest = d; best = i; }
            }
            return best;
        }

        private void Testify(DistrictSimulation sim, ref Walker w, Transform body, float dt)
        {
            var record = sim.Witnesses[w.Witness];
            var goal = new Vector3(record.Location.X, 0, record.Location.Z);
            goal.y = LittleItaly.Pavement(goal.x, goal.z);
            var heading = goal - body.position;
            heading.y = 0;
            // The chosen passer-by may stand some metres away, so let them catch up faster than they run.
            float speed = Mathf.Max(flight, heading.magnitude * 2.2f);
            body.position = Vector3.MoveTowards(body.position, goal, speed * dt);
            if (heading.sqrMagnitude > .02f) body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(heading), dt * 420);
        }

        private void Rejoin(ref Walker w, Vector3 at)
        {
            w.BlockX = Mathf.Clamp(Mathf.FloorToInt(at.x / grid.x), -Near, Near - 1);
            w.BlockZ = Mathf.Clamp(Mathf.FloorToInt(at.z / grid.y), -Near, Near - 1);
            w.SideX = at.x > (w.BlockX + .5f) * grid.x ? 1 : -1;
            w.SideZ = Random.value < .5f ? -1 : 1;
            w.Goal = Corner(w);
        }

        /// <summary>Street position of the person playing a witness, for the marker on the map.</summary>
        public bool TryWitness(int site, out Vector3 position)
        {
            position = default;
            if (people == null || witnessOf[site] < 0) return false;
            position = people[witnessOf[site]].Root.position;
            return true;
        }
    }
}
