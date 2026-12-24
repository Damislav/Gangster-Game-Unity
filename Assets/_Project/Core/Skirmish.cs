using System;

namespace MafiaSim.Core
{
    /// <summary>What a fighter's legs are doing.</summary>
    public enum Footwork
    {
        /// <summary>Standing or crouching in place.</summary>
        Hold,
        /// <summary>Running to another position without shooting.</summary>
        Dash,
        /// <summary>Walking with the gun raised.</summary>
        Advance,
        /// <summary>Running at somebody with bare hands.</summary>
        Rush
    }

    /// <summary>Movement inside a fight: changing cover, stepping into the open, charging and punching.</summary>
    public sealed partial class DistrictSimulation
    {
        private const float Elbow = .9f;            // metres two fighters keep between each other
        private const float BodyMargin = .28f, CornerMargin = .42f;     // clearance around cars and crates

        private bool Maneuvers => Tactics != null && Tactics.MoveTicks > 0;

        /// <summary>Whether a fighter is on the move inside a fight, without leaving the post.</summary>
        public bool Shifting(int member) => Fighters != null && Fighters[member].Feet != Footwork.Hold;

        /// <summary>Whether a fighter is completely behind cover between two bursts.</summary>
        public bool Ducked(int member)
        {
            if (!Maneuvers || !InCover(member) || !Contested(Crew[member].Destination)) return false;
            ref var fighter = ref Fighters[member];
            int now = (int)Clock.Ticks, peek = Math.Max(1, Tactics.Interval / 3);
            return fighter.NextShot - now > peek && now - fighter.LastShot > peek && now - fighter.Grabbed > Tactics.Interval;
        }

        // ---------------------------------------------------------------- firefight at an address
        // Change position between bursts. The formation is the player's order, the exact spot is the soldier's choice.
        private void Maneuver(int member, int site)
        {
            if (!Maneuvers) return;
            ref var fighter = ref Fighters[member];
            int now = (int)Clock.Ticks;
            if (fighter.Feet != Footwork.Hold)
            {
                bool dash = fighter.Feet == Footwork.Dash;
                if (!Step(member, fighter.Post, dash ? Tactics.DashPace : Tactics.AdvancePace)) return;
                fighter.Feet = Footwork.Hold;
                // A man who just ran needs a moment before the first aimed shot.
                if (dash) fighter.NextShot = Math.Max(fighter.NextShot, now + Tactics.Interval / 3);
                return;
            }
            if (Crew[member].Order == Order.Operate) return;                // the operator stays at the door
            bool first = fighter.NextMove == 0;
            if (!first && now < fighter.NextMove) return;
            fighter.NextMove = now + Math.Max(1, (int)(Tactics.MoveTicks * (1 + .35f * Noise(member * 149 + now))));
            if (!first) Reposition(member, site);
        }

        private void Reposition(int member, int site)
        {
            ref var actor = ref Crew[member];
            ref var fighter = ref Fighters[member];
            bool hurt = actor.Health * 100 < maxHealth[member] * Tactics.HurtPercent;
            // Careful soldiers look for cover once they bleed. Aggressive ones carry on.
            if (hurt && actor.Stance == Stance.Defensive) fighter.Formation = Formation.Cover;
            if (fighter.Formation == Formation.Cover)
            {
                bool bold = actor.Stance == Stance.Aggressive && !hurt && !fighter.Open && Noise(member * 311 + (int)Clock.Ticks) > -.2f;
                if (!bold)
                {
                    fighter.Open = false;
                    fighter.Slot = OtherSlot(member, site);
                    Go(member, Position(site, actor.Order == Order.Takeover, Formation.Cover, fighter.Slot), Footwork.Dash);
                    return;
                }
            }
            int rival = Nearest(member, site);
            if (rival < 0 || !OpenGround(member, Crew[rival].Location, site, out var spot)) return;
            fighter.Open = true;
            Go(member, spot, Footwork.Advance);
        }

        private void Go(int member, Point post, Footwork feet)
        {
            if (Crew[member].Location.Distance(post) < .1f) return;
            Fighters[member].Post = post;
            Fighters[member].Feet = feet;
        }

        // Another free place behind the same kind of cover, or the old one when everything is taken.
        private int OtherSlot(int member, int site)
        {
            ref var fighter = ref Fighters[member];
            int start = (int)((Noise(member * 73 + (int)Clock.Ticks) + 1) * 2.5f);
            for (int k = 0; k < 6; k++)
            {
                int slot = (start + k) % 6;
                bool car = slot % 2 == 0;
                if (slot == fighter.Slot || fighter.Shelter == Shelter.Car && !car || fighter.Shelter == Shelter.Crates && car) continue;
                if (SlotFree(member, slot)) return slot;
            }
            return fighter.Slot;
        }

        private bool SlotFree(int member, int slot)
        {
            ref var actor = ref Crew[member];
            for (int j = 0; j < Crew.Length; j++)
                if (member != j && Crew[j].Destination == actor.Destination && Crew[j].Family == actor.Family && Crew[j].Order == actor.Order &&
                    Fighters[j].Formation == Fighters[member].Formation && Fighters[j].Slot == slot) return false;
            return true;
        }

        // A place in the open, a few steps closer to the enemy and a little to the side.
        private bool OpenGround(int member, Point enemy, int site, out Point spot)
        {
            var at = Crew[member].Location;
            float metres = at.Distance(enemy);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float side = Noise(member * 97 + (int)Clock.Ticks + attempt * 41) * 2.2f;
                float ahead = Math.Max(0, Math.Min(2.2f, metres - 3.2f)) * (attempt < 2 ? 1 : 0);
                float x = (enemy.X - at.X) / Math.Max(.1f, metres), z = (enemy.Z - at.Z) / Math.Max(.1f, metres);
                spot = new Point(Math.Max(-7.3f, Math.Min(7.3f, at.X + x * ahead - z * side)), at.Z + z * ahead + x * side);
                if (!Crowded(member, spot) && !InsideBarrier(spot, site)) return true;
            }
            spot = at;
            return false;
        }

        private bool Crowded(int member, Point spot)
        {
            for (int j = 0; j < Crew.Length; j++)
                if (j != member && Crew[j].Condition == Condition.Active &&
                    (Fighters[j].Feet == Footwork.Dash || Fighters[j].Feet == Footwork.Advance ? Fighters[j].Post : Crew[j].Location).Distance(spot) < Elbow) return true;
            return false;
        }

        private bool InsideBarrier(Point spot, int site)
        {
            if (site < 0 || Obstacles[site] == null) return false;
            foreach (var barrier in Obstacles[site]) if (barrier.Contains(spot, BodyMargin)) return true;
            return false;
        }

        private int Nearest(int member, int site)
        {
            int pick = -1;
            float best = float.MaxValue;
            for (int j = 0; j < Crew.Length; j++)
            {
                if (Crew[j].Family == Crew[member].Family || !Target(j, site)) continue;
                float metres = Crew[member].Location.Distance(Crew[j].Location);
                if (metres < best) { best = metres; pick = j; }
            }
            return pick;
        }

        // Somebody who runs into the fight can be hit before he reaches his place.
        private bool Target(int member, int site)
        {
            if (Ready(member, site)) return true;
            ref var actor = ref Crew[member];
            return Maneuvers && RideOf(member) < 0 && actor.Destination == site && actor.Travelling && actor.Condition == Condition.Active && actor.Order is Order.Takeover or Order.Guard &&
                actor.Destination == site && actor.Location.Distance(Catalog[site].Door) < 10;
        }

        // The last defender is gone. The attackers walk up to the door.
        private void Secure(int site)
        {
            if (!Maneuvers) return;
            var door = Catalog[site].Door;
            for (int i = 0; i < Crew.Length; i++)
            {
                if (!Ready(i, site) || Crew[i].Order != Order.Takeover) continue;
                ref var fighter = ref Fighters[i];
                var spot = new Point(door.X + (door.X < 0 ? 1 : -1) * (.5f + i % 2 * .8f), door.Z + (i % PlayerCount - 1) * .95f);
                fighter.Open = true;
                fighter.Feet = Crew[i].Location.Distance(spot) < .1f || Step(i, spot, Tactics.AdvancePace) ? Footwork.Hold : Footwork.Advance;
            }
        }

        // After a fight everybody walks back to the post.
        private void Regroup(int site)
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                if (Crew[i].Destination != site) continue;
                bool away = Crew[i].Location.Distance(Crew[i].Goal) > .01f;
                Calm(i);
                if (!away || Crew[i].Condition != Condition.Active) continue;
                if (Crew[i].Order == Order.Guard) Deploy(i);
                else Crew[i].Travelling = true;
            }
        }

        private void Calm(int member)
        {
            if (Fighters == null) return;
            ref var fighter = ref Fighters[member];
            fighter.Feet = Footwork.Hold;
            fighter.Open = false;
            fighter.NextMove = fighter.Burst = 0;
        }

        // ---------------------------------------------------------------- shooting rhythm
        // Two or three quick shots, then a pause behind cover. On average this is as fast as a steady rhythm.
        private int NextShotDelay(int member, int interval)
        {
            if (!Maneuvers) return interval;
            ref var fighter = ref Fighters[member];
            int burst = Math.Max(1, Tactics.BurstShots);
            float spread = 1 + .18f * Noise(member * 37 + fighter.Shots * 59 + (int)Clock.Ticks * 7);
            bool last = ++fighter.Burst >= burst;
            if (last) fighter.Burst = 0;
            return Math.Max(1, (int)(interval * spread * (last ? (burst + 1) * .5f : .5f)));
        }

        // ---------------------------------------------------------------- fists
        // Without a gun a soldier runs at the enemy and swings.
        private void Brawl(int member, int rival)
        {
            ref var fighter = ref Fighters[member];
            if (rival < 0) { fighter.Feet = Footwork.Hold; return; }
            var at = Crew[member].Location;
            var enemy = Crew[rival].Location;
            fighter.Aim = enemy;
            if (at.Distance(enemy) > Tactics.PunchReach)
            {
                fighter.Feet = Footwork.Rush;
                Step(member, Ringside(at, enemy, Tactics.PunchReach * .85f, member), Tactics.DashPace);
                return;
            }
            fighter.Feet = Footwork.Hold;
            if (Clock.Ticks < fighter.NextPunch) return;
            Punch(member, rival);
        }

        // Several attackers spread around one man instead of standing inside each other.
        private static Point Ringside(Point from, Point enemy, float metres, int member)
        {
            double angle = Math.Atan2(from.Z - enemy.Z, from.X - enemy.X) + (member % 3 - 1) * .5;
            return new Point(enemy.X + (float)Math.Cos(angle) * metres, enemy.Z + (float)Math.Sin(angle) * metres);
        }

        private void Punch(int member, int rival)
        {
            ref var fighter = ref Fighters[member];
            ref var victim = ref Fighters[rival];
            int now = (int)Clock.Ticks, muscle = Crew[member].Muscle;
            fighter.Punches++;
            fighter.NextPunch = now + Math.Max(1, (int)(Tactics.PunchTicks * (1 + .25f * Noise(member * 53 + fighter.Punches * 19 + now))));
            fighter.Victim = -1;
            victim.Grabbed = now;                                           // nobody ducks with a man on top of him
            if (Noise(member * 613 + fighter.Punches * 97 + now * 31) * 50 + 50 > 64 + (muscle - 5) * 5) return;
            fighter.Victim = rival;
            hits[rival] += Tactics.PunchDamage + muscle / 2;
            victim.NextShot = Math.Max(victim.NextShot, now + Tactics.PunchTicks * 2 / 3);     // a fist in the face spoils the aim
            var from = Crew[member].Location;
            var to = Crew[rival].Location;
            bool head = fighter.Punches % 3 != 0;
            float metres = Math.Max(.1f, from.Distance(to));
            victim.Wound = head ? Contact.Head : Contact.Torso;
            victim.Impact = new System.Numerics.Vector3(to.X, head ? 1.62f : 1.2f, to.Z);
            victim.Impulse = new System.Numerics.Vector3((to.X - from.X) / metres, .05f, (to.Z - from.Z) / metres) * .3f;
        }

        // Everybody is hurt at the same moment, so nobody profits from a lower crew number.
        private void ApplyHits()
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                if (hits[i] == 0) continue;
                Crew[i].Health = Math.Max(0, Crew[i].Health - hits[i]);
                Fighters[i].HitTick = (int)Clock.Ticks;
                hits[i] = 0;
                if (Crew[i].Health > 0) continue;
                bool murder = Hunted(i);
                if (!Collapse(i)) Hospital(i);
                else if (murder) Finished(i);
            }
        }

        // ---------------------------------------------------------------- walking around things
        // One step towards a place. Returns true on arrival.
        private bool Step(int member, Point goal, float pace)
        {
            ref var actor = ref Crew[member];
            if (actor.Health * 100 < maxHealth[member] * Tactics.HurtPercent) pace *= .75f;
            actor.Location = actor.Location.Travel(Around(actor.Location, goal), pace * Clock.Step);
            return actor.Location.Distance(goal) < .02f;
        }

        // The way to a goal that does not lead through a parked car or a stack of crates.
        private Point Around(Point from, Point to) => Cars == null || Motions == null ? AroundCover(from, to) : RoundVehicles(from, AroundCover(from, to));

        private Point AroundCover(Point from, Point to)
        {
            if (!Maneuvers) return to;
            float nearest = 2;
            int site = -1;
            for (int s = 0; s < Obstacles.Length; s++)
                for (int k = 0; Obstacles[s] != null && k < Obstacles[s].Length; k++)
                    if (InTheWay(Obstacles[s][k], from, to, from, to, out float enter) && enter < nearest) { nearest = enter; site = s; }
            return site < 0 ? to : ShortestWay(Obstacles[site], from, to);
        }

        // A soldier who starts or ends right beside an obstacle may touch it. Glass hangs above the car body and blocks nobody.
        private static bool InTheWay(in Barrier barrier, Point from, Point to, Point start, Point goal, out float enter)
        {
            enter = 2;
            return barrier.Material != Contact.Glass && !barrier.Contains(start, BodyMargin) && !barrier.Contains(goal, BodyMargin) && barrier.Crosses(from, to, BodyMargin, out enter);
        }

        private static bool Clear(Barrier[] barriers, Point from, Point to, Point start, Point goal)
        {
            foreach (ref readonly var barrier in barriers.AsSpan()) if (InTheWay(barrier, from, to, start, goal, out _)) return false;
            return true;
        }

        private readonly Point[] corners = new Point[24];
        private readonly float[] walked = new float[24];
        private readonly bool[] visited = new bool[24];

        // Dijkstra over the corners of one group of obstacles, from the goal backwards. The result is the first corner to walk to.
        // Real path lengths never change their mind halfway, so nobody runs back and forth between two corners.
        private Point ShortestWay(Barrier[] barriers, Point from, Point to)
        {
            int count = 0;
            foreach (ref readonly var barrier in barriers.AsSpan())
                for (int c = 0; barrier.Material != Contact.Glass && c < 4 && count < corners.Length; c++)
                {
                    corners[count] = barrier.Corner(c, CornerMargin);
                    visited[count] = false;
                    walked[count] = Clear(barriers, corners[count], to, from, to) ? corners[count].Distance(to) : float.MaxValue;
                    count++;
                }
            for (int round = 0; round < count; round++)
            {
                int near = -1;
                for (int c = 0; c < count; c++) if (!visited[c] && walked[c] < float.MaxValue && (near < 0 || walked[c] < walked[near])) near = c;
                if (near < 0) break;
                visited[near] = true;
                for (int c = 0; c < count; c++)
                {
                    float length = walked[near] + corners[near].Distance(corners[c]);
                    if (!visited[c] && length < walked[c] && Clear(barriers, corners[c], corners[near], from, to)) walked[c] = length;
                }
            }
            float best = float.MaxValue;
            var pick = to;
            for (int c = 0; c < count; c++)
            {
                float first = from.Distance(corners[c]);
                if (walked[c] == float.MaxValue || first < .02f || first + walked[c] >= best || !Clear(barriers, from, corners[c], from, to)) continue;
                best = first + walked[c];
                pick = corners[c];
            }
            return pick;
        }
    }
}
