using System.Collections.Generic;
using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Plays jobs on the street: the keeper at the door, the blast, the fire and the boarded windows.
    /// Every shopkeeper is a named resident with a body of their own, which stays theirs for life: at the counter, led away or dead on the step.
    /// Reads the simulation only. Removing this component changes nothing about the rules.
    /// </summary>
    public sealed class JobStage : MonoBehaviour
    {
        [Header("Effects"), SerializeField, Tooltip("Explosion of a bomb.")] private ParticleSystem blast;
        [SerializeField, Tooltip("Fire in a shop, looped while it burns.")] private ParticleSystem fire;
        [SerializeField, Tooltip("Window glass on the pavement.")] private ParticleSystem glass;
        [SerializeField, Tooltip("Planks over the windows of a closed address.")] private GameObject boards;
        [Header("Keepers"), SerializeField, Tooltip("Distance of the keeper's place in front of the door, in metres from the door frame.")] private float porch = .72f;
        [SerializeField, Tooltip("Cloth moves on keepers closer than this to the camera.")] private float tailoring = 30;

        private LittleItaly city;
        private DistrictSimulation sim;
        private StreetView view;
        private Workshop art;
        private Wardrobe wardrobe;
        private Transform[] places;                 // one frame per mark. Forward points into the house
        private ParticleSystem[] fires;
        private Light[] glow;
        private GameObject[] planks;
        private int[] bombs;
        private int[] keeper;                       // resident who runs each address, as last seen, or -1
        private bool[] owned;                       // per resident: has a keeper body
        private readonly List<Civilian> cast = new();
        private int seen;

        /// <summary>Assign effects from the authoring tool.</summary>
        public void Wire(ParticleSystem explosion, ParticleSystem burning, ParticleSystem shards, GameObject shutters)
        {
            blast = explosion; fire = burning; glass = shards; boards = shutters;
        }

        internal void Open(LittleItaly director, Workshop workshop, Wardrobe clothes)
        {
            city = director;
            sim = city.Sim;
            art = workshop;
            wardrobe = clothes;
            if (sim.Jobs == null) { enabled = false; return; }
            view = city.View;
            int count = sim.Marks.Length;
            places = new Transform[count];
            fires = new ParticleSystem[count];
            glow = new Light[count];
            planks = new GameObject[count];
            bombs = new int[count];
            keeper = new int[count];
            for (int m = 0; m < count; m++)
            {
                places[m] = m < city.fronts.Length ? city.fronts[m].transform : city.shops[m - city.fronts.Length].transform;
                fires[m] = Instantiate(fire, places[m].TransformPoint(new Vector3(0, 1.4f, -.4f)), places[m].rotation, transform);
                glow[m] = fires[m].GetComponentInChildren<Light>(true);
                planks[m] = Instantiate(boards, places[m].position, places[m].rotation, transform);
                planks[m].SetActive(false);
                bombs[m] = keeper[m] = -1;
            }
            blast = Instantiate(blast, transform);
            glass = Instantiate(glass, transform);
            if (sim.Residents == null) return;
            owned = new bool[sim.Residents.Length];
            // The first keepers wear the clothes chosen for their shop in the Inspector, when they suit the person.
            for (int m = 0; m < count; m++) Hire(m, sim.KeeperOf(m), Chosen(m));
        }

        // Look of the original keeper from the shop asset, or -1.
        private int Chosen(int mark)
        {
            if (mark >= city.fronts.Length) return city.shops[mark - city.fronts.Length].shop.look;
            var looks = city.charter.underworld.managerLooks;
            return mark < looks.Length ? Mathf.Clamp(looks[mark], 0, 14) : -1;
        }

        private void Hire(int mark, int person, int atelier = -1)
        {
            keeper[mark] = person;
            if (person < 0 || owned[person]) return;
            ref var record = ref sim.Residents[person];
            if (atelier >= 0 && Civilian.Female(atelier) != record.Woman) atelier = -1;
            owned[person] = true;
            cast.Add(new Civilian(transform, city, record.Look, mark, art, wardrobe, atelier) { Person = person });
        }

        private void OnDestroy()
        {
            foreach (var player in cast) player.Body.Dispose();
        }

        /// <summary>World direction into the building at an address.</summary>
        internal Quaternion Facing(int mark) => places[mark].rotation;

        /// <summary>Whether a resident is drawn here as a shopkeeper, present or former.</summary>
        internal bool Owns(int resident) => owned != null && (uint)resident < owned.Length && owned[resident];

        internal void Draw(float dt)
        {
            if (sim.Jobs == null) return;
            view.Advance();
            for (int m = 0; m < places.Length; m++) Damage(m);
            for (; seen < sim.Reported; seen++) Finish(sim.Reports[seen % sim.Reports.Length]);
            if (owned == null) return;
            // A new keeper takes over. One new body per frame at most, so a hitch never piles up.
            for (int m = 0; m < places.Length; m++)
            {
                int now = sim.KeeperOf(m);
                if (now == keeper[m]) continue;
                bool needsBody = now >= 0 && !owned[now];
                Hire(m, now);
                if (needsBody) break;
            }
            foreach (var player in cast) Play(player);
        }

        private void Play(Civilian player)
        {
            ref var record = ref sim.Residents[player.Person];
            int visitor = sim.VisitorOf(player.Person);
            int mark = sim.KeeperOf(player.Mark) == player.Person ? player.Mark : -1;
            var step = Porch.None;
            if (mark >= 0 && record.Place == Whereabouts.Indoors && visitor >= 0 && Comes(sim.Tasks[visitor].Kind)) step = Door(mark);
            if (!player.Shown && record.Place == Whereabouts.Indoors && !step.Open) return;
            bool close = (player.Position - city.lens.transform.position).sqrMagnitude < tailoring * tailoring;
            player.Draw(view, record, visitor, step, close);
        }

        // Nobody comes to the door for a fire, a bomb, broken windows or a break-in.
        private static bool Comes(JobKind kind) => kind is not (JobKind.Vandalize or JobKind.Torch or JobKind.Bomb or JobKind.RobArmoury or JobKind.Rescue);

        private Porch Door(int mark)
        {
            var place = places[mark];
            var at = place.TransformPoint(new Vector3(0, 0, -porch));
            at.y = 0;
            return new Porch(at, place.rotation * Quaternion.Euler(0, 180, 0));
        }

        /// <summary>Feet of a keeper's body that can be seen.</summary>
        internal bool TryKeeper(int resident, out Vector3 position)
        {
            var player = Find(resident);
            position = player != null ? player.Anchor : default;
            return player != null;
        }

        /// <summary>Ground under the chest and direction to the head of a keeper lying on the ground.</summary>
        internal bool TryBody(int resident, out Vector3 chest, out Vector3 head)
        {
            var player = Find(resident);
            if (player != null) return player.TryBody(view, out chest, out head);
            chest = head = default;
            return false;
        }

        private Civilian Find(int resident)
        {
            if (!Owns(resident)) return null;
            foreach (var player in cast) if (player.Person == resident && player.Shown) return player;
            return null;
        }

        /// <summary>Offer the keepers to the crowd's mouse test.</summary>
        internal void Pick(Camera lens, Vector2 pointer, float pixels, ref int pick, ref float best)
        {
            foreach (var player in cast) Crowd.Consider(player, lens, pointer, pixels, ref pick, ref best);
        }

        // ---------------------------------------------------------------- buildings
        private void Damage(int m)
        {
            ref var mark = ref sim.Marks[m];
            long now = sim.Clock.Ticks;
            if (bombs[m] >= 0 && mark.Bomber < 0) Explode(m);
            bombs[m] = mark.Bomber;
            bool shut = mark.ClosedUntil > now && mark.BurningUntil <= now, burning = mark.BurningUntil > now;
            if (planks[m].activeSelf != shut) planks[m].SetActive(shut);
            if (burning != fires[m].isEmitting)
            {
                if (burning) fires[m].Play(true);
                else fires[m].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                glow[m].enabled = burning;
            }
            if (burning) glow[m].intensity = 3.5f * city.LampPower * (.8f + .2f * Mathf.PerlinNoise(Time.time * 7, m * 3.1f));
        }

        private void Explode(int m)
        {
            var at = places[m].TransformPoint(new Vector3(0, 1.7f, -1.5f));
            blast.transform.SetPositionAndRotation(at, places[m].rotation);
            blast.Play(true);
            Shatter(m);
            city.Boom(at);
        }

        private void Shatter(int m)
        {
            glass.transform.SetPositionAndRotation(places[m].TransformPoint(new Vector3(0, 1.7f, -.2f)), places[m].rotation);
            glass.Play(true);
        }

        // ---------------------------------------------------------------- finished jobs
        private void Finish(in JobReport report)
        {
            if (!report.Success) return;                            // soldiers show their own wounds
            if (report.Aim == Aim.Resident) { Struck(report); return; }
            if (report.Aim != Aim.Address) return;
            var place = places[report.Mark];
            var chest = place.TransformPoint(new Vector3(0, 1.3f, -porch));
            int person = keeper[report.Mark];
            if (person >= 0 && TryKeeper(person, out var feet)) chest = feet + Vector3.up * 1.3f;
            switch (report.Kind)
            {
                case JobKind.Vandalize: case JobKind.Raid: Shatter(report.Mark); break;
                case JobKind.BeatUp: case JobKind.BreakKnees: if (city.blood) city.blood.Splash(chest, place.right); break;
                case JobKind.Kill: Shot(report.Member, chest, place.forward); break;
            }
        }

        // A job on a civilian in the street. The body itself falls when the simulation puts the person down.
        private void Struck(in JobReport report)
        {
            if (!city.crowd || !city.crowd.TryResident(report.Who, out var feet)) return;
            var chest = feet + Vector3.up * 1.3f;
            var from = city.models[report.Member].position;
            switch (report.Kind)
            {
                case JobKind.BeatUp: case JobKind.BreakKnees: if (city.blood) city.blood.Splash(chest, chest - from); break;
                case JobKind.Kill: Shot(report.Member, chest, chest - from); break;
            }
        }

        private void Shot(int member, Vector3 chest, Vector3 direction)
        {
            city.Shoot(member, chest);
            if (city.blood) city.blood.Splash(chest, direction);
        }
    }
}
