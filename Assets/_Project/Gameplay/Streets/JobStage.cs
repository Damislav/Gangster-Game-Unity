using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Plays jobs on the street: the keeper at the door, the blast, the fire and the boarded windows.
    /// Reads the simulation only. Removing this component changes nothing about the rules.
    /// </summary>
    public sealed class JobStage : MonoBehaviour
    {
        [Header("Effects"), SerializeField, Tooltip("Explosion of a bomb.")] private ParticleSystem blast;
        [SerializeField, Tooltip("Fire in a shop, looped while it burns.")] private ParticleSystem fire;
        [SerializeField, Tooltip("Window glass on the pavement.")] private ParticleSystem glass;
        [SerializeField, Tooltip("Planks over the windows of a closed address.")] private GameObject boards;
        [Header("Timing"), SerializeField, Tooltip("Seconds a body stays on the pavement.")] private float bodySeconds = 16;
        [SerializeField, Tooltip("Distance at which people run from an explosion.")] private float panic = 34;

        private const float Porch = -.72f;          // keeper's place in front of the shop, along the street normal

        private struct Player
        {
            internal Pedestrian Body;
            internal bool Outside;                  // hidden behind the counter otherwise
            internal float Fallen;                  // seconds on the ground, or zero
            internal bool Dying;
        }

        private LittleItaly city;
        private DistrictSimulation sim;
        private Transform[] places;                 // one frame per mark. Forward points into the house
        private ParticleSystem[] fires;
        private Light[] glow;
        private GameObject[] planks;
        private int[] bombs;
        private Player[] cast;                      // one keeper per mark. Hidden ones cost nothing per frame
        private int seen;

        /// <summary>Assign effects from the authoring tool.</summary>
        public void Wire(ParticleSystem explosion, ParticleSystem burning, ParticleSystem shards, GameObject shutters)
        {
            blast = explosion; fire = burning; glass = shards; boards = shutters;
        }

        internal void Open(LittleItaly director, Workshop art, Wardrobe wardrobe)
        {
            city = director;
            sim = city.Sim;
            if (sim.Jobs == null) { enabled = false; return; }
            int count = sim.Marks.Length;
            places = new Transform[count];
            fires = new ParticleSystem[count];
            glow = new Light[count];
            planks = new GameObject[count];
            bombs = new int[count];
            for (int m = 0; m < count; m++)
            {
                places[m] = m < city.fronts.Length ? city.fronts[m].transform : city.shops[m - city.fronts.Length].transform;
                fires[m] = Instantiate(fire, places[m].TransformPoint(new Vector3(0, 1.4f, -.4f)), places[m].rotation, transform);
                glow[m] = fires[m].GetComponentInChildren<Light>(true);
                planks[m] = Instantiate(boards, places[m].position, places[m].rotation, transform);
                planks[m].SetActive(false);
                bombs[m] = -1;
            }
            blast = Instantiate(blast, transform);
            glass = Instantiate(glass, transform);
            cast = new Player[count];
            for (int m = 0; m < count; m++)
            {
                cast[m].Body = new Pedestrian(transform, city.charter, 40 + m * 3, art, wardrobe, Look(m));
                cast[m].Body.Root.gameObject.SetActive(false);
            }
        }

        private int Look(int mark)
        {
            if (mark >= city.fronts.Length) return city.shops[mark - city.fronts.Length].shop.look;
            var looks = city.charter.underworld.managerLooks;
            return mark < looks.Length ? Mathf.Clamp(looks[mark], 0, 14) : mark % 15;
        }

        private void OnDestroy()
        {
            if (cast == null) return;
            foreach (var player in cast) player.Body.Dispose();
        }

        /// <summary>World direction into the building at an address.</summary>
        internal Quaternion Facing(int mark) => places[mark].rotation;

        internal void Draw(float dt)
        {
            if (sim.Jobs == null) return;
            for (int m = 0; m < places.Length; m++)
            {
                Damage(m);
                if (!cast[m].Outside && Visiting(m)) Enter(m);
            }
            for (; seen < sim.Reported; seen++) Finish(sim.Reports[seen % sim.Reports.Length]);
            for (int m = 0; m < cast.Length; m++) if (cast[m].Outside) Act(m, dt);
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
            if (city.crowd) city.crowd.Scare(at, panic);
        }

        private void Shatter(int m)
        {
            glass.transform.SetPositionAndRotation(places[m].TransformPoint(new Vector3(0, 1.7f, -.2f)), places[m].rotation);
            glass.Play(true);
        }

        // ---------------------------------------------------------------- people
        // Somebody is at the door and has started to work on a person.
        private bool Visiting(int m)
        {
            if (sim.Marks[m].State is KeeperState.Held or KeeperState.Dead) return false;
            for (int i = 0; i < sim.Tasks.Length; i++)
                if (sim.Tasks[i].Active && sim.Tasks[i].Started > 0 && sim.Tasks[i].Mark == m && sim.Tasks[i].Kind is not (JobKind.Vandalize or JobKind.Torch or JobKind.Bomb or JobKind.RobArmoury)) return true;
            return false;
        }

        private void Enter(int m)
        {
            ref var player = ref cast[m];
            player.Outside = true;
            player.Fallen = 0;
            player.Dying = false;
            var root = player.Body.Root;
            root.SetPositionAndRotation(places[m].TransformPoint(new Vector3(0, .135f - places[m].position.y, Porch)), places[m].rotation * Quaternion.Euler(0, 180, 0));
            root.gameObject.SetActive(true);
        }

        private void Act(int m, float dt)
        {
            ref var player = ref cast[m];
            bool visited = Visiting(m);
            if (player.Dying) player.Fallen += dt;
            else player.Body.Act = visited ? Mood(m) : Gesture.Rest;
            if (player.Dying)
            {
                // Topples along the shop front, so the body never sinks into the wall.
                float fall = Mathf.Clamp01(player.Fallen / .7f);
                player.Body.Root.rotation = places[m].rotation * Quaternion.Euler(0, 180, 0) * Quaternion.Euler(0, 0, 86 * fall * fall);
                player.Body.Act = Gesture.Rest;
            }
            if (dt > 0) player.Body.Animate(Vector3.zero, dt, city.distance < 30);
            if (player.Dying ? player.Fallen < bodySeconds : visited) return;
            player.Body.Root.gameObject.SetActive(false);
            player.Outside = false;
        }

        private Gesture Mood(int m)
        {
            for (int i = 0; i < sim.Tasks.Length; i++)
                if (sim.Tasks[i].Active && sim.Tasks[i].Started > 0 && sim.Tasks[i].Mark == m && sim.Tasks[i].Kind is JobKind.BeatUp or JobKind.BreakKnees or JobKind.Raid or JobKind.Kidnap or JobKind.Kill) return Gesture.Cower;
            return Gesture.Talk;
        }

        private void Finish(in JobReport report)
        {
            if (!report.Success) return;
            var place = places[report.Mark];
            var chest = place.TransformPoint(new Vector3(0, 1.3f, Porch));
            switch (report.Kind)
            {
                case JobKind.Vandalize: case JobKind.Raid: Shatter(report.Mark); break;
                case JobKind.BeatUp: case JobKind.BreakKnees: if (city.blood) city.blood.Splash(chest, place.right); break;
                case JobKind.Kill: Die(report, chest); break;
            }
        }

        private void Die(in JobReport report, Vector3 chest)
        {
            city.Shoot(report.Member, chest);
            if (city.crowd) city.crowd.Scare(chest, panic * .6f);
            if (city.blood) city.blood.Splash(chest, places[report.Mark].forward);
            if (!cast[report.Mark].Outside || sim.Marks[report.Mark].State != KeeperState.Dead) return;      // a soldier died, and his own body falls
            cast[report.Mark].Dying = true;
            if (city.blood) city.blood.Pool(places[report.Mark].TransformPoint(new Vector3(.9f, .135f - places[report.Mark].position.y, Porch)));
        }
    }
}
