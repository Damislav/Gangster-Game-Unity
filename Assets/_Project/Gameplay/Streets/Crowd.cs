using System;
using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Draws the named people of the district. The simulation decides where everybody walks, waits, runs and lies.
    /// Each body slot is one Resident.Look, and the simulation never lets two people of the same look outdoors together,
    /// so a face and a coat always belong to one name. Shopkeepers are drawn by <see cref="JobStage"/>.
    /// </summary>
    public sealed class Crowd : MonoBehaviour
    {
        [Header("People"), SerializeField, Tooltip("Bodies built at the start. The simulation may ask for more, never for fewer."), Range(0, 60)]
        private int population = 30;
        [SerializeField, Tooltip("Cloth moves on people closer than this to the camera focus.")] private float tailoring = 24;
        [SerializeField, Tooltip("Captors within this distance of a prisoner walk with the gun raised.")] private float escort = 2.4f;
        [Header("Streets"), SerializeField, Tooltip("Distance between avenue centres and between cross street centres.")] private Vector2 grid = new(44, 53.3f);
        [SerializeField, Tooltip("Sidewalk height in metres.")] private float kerbHeight = .135f;
        [SerializeField, Tooltip("Distance from a street centre to the kerb.")] private float kerb = 5.3f;
        [SerializeField, Tooltip("Distance from a street centre to the house fronts.")] private float houseLine = 8.15f;
        [SerializeField, Tooltip("District signal plan.")] private TrafficSignals signals;

        private LittleItaly city;
        private DistrictSimulation sim;
        private StreetView view;
        private Civilian[] bodies;
        private bool[] escorts;                     // per crew member: walks a prisoner
        private float density = 1;
        private Func<bool, bool> crossing;

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(TrafficSignals plan) => signals = plan;

        internal void Open(LittleItaly director, Workshop art, Wardrobe wardrobe)
        {
            city = director;
            sim = city.Sim;
            escorts = new bool[sim.Crew.Length];
            if (sim.Residents == null) return;                     // scenarios without named people have no crowd
            view = city.View;
            view.Plan = new PavementPlan { grid = grid, kerbHeight = kerbHeight, kerb = kerb, houseLine = houseLine };
            bodies = new Civilian[Mathf.Max(population, sim.BodyCount)];
            for (int look = 0; look < bodies.Length; look++) bodies[look] = new Civilian(transform, city, look, -1, art, wardrobe);
            crossing = SafeToCross;
            sim.MayCross = crossing;
            SetDensity(density);
        }

        private bool SafeToCross(bool alongX) => !signals || signals.SafeToCross(alongX);

        private void OnDestroy()
        {
            if (bodies == null) return;
            foreach (var body in bodies) body.Body.Dispose();
            if (sim != null && sim.MayCross == crossing) sim.MayCross = null;
        }

        /// <summary>Use a share of the bodies for people who simply walk about.</summary>
        public void SetDensity(float share)
        {
            density = Mathf.Clamp01(share);
            if (bodies == null) return;
            sim.StreetLimit = Mathf.RoundToInt(bodies.Length * density);
        }

        /// <summary>Report people on the roadway, so cars wait for them.</summary>
        public void Announce(RoadUsers users)
        {
            if (bodies == null) return;
            foreach (var body in bodies)
                if (body.Shown && view.Plan.Roadway(body.Position)) users.Add(body.Anchor, .5f);
        }

        internal void Walk(DistrictSimulation simulation, float dt, bool near)
        {
            if (bodies == null) return;
            view.Advance();
            Cast();
            Array.Clear(escorts, 0, escorts.Length);
            var people = sim.Residents;
            float reach = tailoring * tailoring;
            for (int slot = 0; slot < bodies.Length; slot++)
            {
                var body = bodies[slot];
                if (body.Person < 0) continue;
                bool close = near && (body.Position - city.focus).sqrMagnitude < reach;
                body.Draw(view, people[body.Person], sim.VisitorOf(body.Person), Porch.None, close);
                if (!body.Shown) body.Person = -1;
                else if (people[body.Person].Place == Whereabouts.Led) Escort(body.Position);
            }
        }

        // Hand each body to the person of its look who is outdoors now.
        private void Cast()
        {
            var people = sim.Residents;
            for (int id = 0; id < people.Length; id++)
            {
                var place = people[id].Place;
                if (place is not (Whereabouts.Street or Whereabouts.Fleeing or Whereabouts.Down or Whereabouts.Led)) continue;
                int slot = people[id].Look;
                if ((uint)slot >= bodies.Length || bodies[slot].Person == id) continue;
                if (city.stage && city.stage.Owns(id)) continue;
                var body = bodies[slot];
                // The record says this look belongs to somebody else now, so the old wearer leaves the picture.
                if (body.Shown) body.Hide();
                body.Person = id;
            }
            // A person who became a shopkeeper is drawn by the stage from now on.
            if (!city.stage) return;
            foreach (var body in bodies)
                if (body.Person >= 0 && city.stage.Owns(body.Person))
                {
                    body.Hide();
                    body.Person = -1;
                }
        }

        // The soldier next to a prisoner holds his gun on him.
        private void Escort(Vector3 prisoner)
        {
            int best = -1;
            float closest = escort * escort;
            for (int i = 0; i < sim.Crew.Length; i++)
            {
                if (sim.Crew[i].Condition != Condition.Active) continue;
                float d = (city.models[i].position - prisoner).sqrMagnitude;
                if (d < closest) { closest = d; best = i; }
            }
            if (best >= 0) escorts[best] = true;
        }

        /// <summary>Whether a soldier is leading a civilian prisoner away.</summary>
        internal bool Escorting(int member) => escorts != null && member < escorts.Length && escorts[member];

        /// <summary>Civilian closest to the mouse, or -1. Includes shopkeepers at their doors and bodies on the ground.</summary>
        /// <param name="lens">Camera that draws the street.</param>
        /// <param name="pointer">Mouse position in screen pixels, origin bottom left.</param>
        /// <param name="pixels">How far outside a body the pointer may be and still count.</param>
        public int Pick(Camera lens, Vector2 pointer, float pixels)
        {
            if (bodies == null || !lens) return -1;
            int pick = -1;
            float best = float.MaxValue;
            foreach (var body in bodies) Consider(body, lens, pointer, pixels, ref pick, ref best);
            if (city.stage) city.stage.Pick(lens, pointer, pixels, ref pick, ref best);
            return pick;
        }

        // Somebody right under the pointer beats somebody near it. Among those under it, the one closest to the camera wins.
        internal static void Consider(Civilian body, Camera lens, Vector2 pointer, float pixels, ref int pick, ref float best)
        {
            if (body.Person < 0 || !body.Shown) return;
            float outside = body.Reach(lens, pointer, out float depth);
            if (outside > pixels) return;
            float score = outside <= 0 ? depth : 100000 + outside;
            if (score >= best) return;
            best = score;
            pick = body.Person;
        }

        /// <summary>Where a civilian is drawn right now: the feet, or the middle of a body on the ground. False while nobody can see the person.</summary>
        public bool TryResident(int resident, out Vector3 position)
        {
            position = default;
            var body = Find(resident);
            if (body == null) return city && city.stage && city.stage.TryKeeper(resident, out position);
            position = body.Anchor;
            return true;
        }

        /// <summary>Ground under the chest and direction to the head of a civilian lying on the ground.</summary>
        internal bool TryBody(int resident, out Vector3 chest, out Vector3 head)
        {
            var body = Find(resident);
            if (body != null) return body.TryBody(view, out chest, out head);
            chest = head = default;
            return city && city.stage && city.stage.TryBody(resident, out chest, out head);
        }

        private Civilian Find(int resident)
        {
            if (bodies == null || (uint)resident >= sim.Residents.Length) return null;
            int slot = sim.Residents[resident].Look;
            if ((uint)slot >= bodies.Length) return null;
            var body = bodies[slot];
            return body.Person == resident && body.Shown ? body : null;
        }

        /// <summary>Street position of the person playing a witness, for the marker on the map.</summary>
        public bool TryWitness(int site, out Vector3 position)
        {
            position = default;
            if (sim?.Witnesses == null || (uint)site >= sim.Witnesses.Length) return false;
            int person = sim.Witnesses[site].Resident;
            return person >= 0 && TryResident(person, out position);
        }
    }
}
