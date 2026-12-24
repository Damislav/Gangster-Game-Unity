using System;

namespace MafiaSim.Core
{
    /// <summary>Bullets against cars, and what is left of a car after too many of them. The player, rivals and bombs all use the same rules.</summary>
    public sealed partial class DistrictSimulation
    {
        private const float DoorShare = .8f;        // share of a bullet that comes through the door
        private const int BlastFear = 10;           // fear of every address beside the explosion

        // ---------------------------------------------------------------- shooting
        private void CarFights()
        {
            if (Tactics == null) return;
            for (int c = 0; c < Cars.Length; c++)
            {
                if (Cars[c].Family < 0 || Cars[c].State is CarState.Burning or CarState.Wreck || Riders(c) == 0) continue;
                for (int i = 0; i < Crew.Length && Cars[c].State is not CarState.Burning; i++) if (MayShootAt(i, c)) ShootCar(i, c);
                if (Fleeing(c)) ShootBack(c);
            }
        }

        // Somebody with a gun, a free hand and a reason, on foot or in the window of another car.
        private bool MayShootAt(int member, int car)
        {
            ref var actor = ref Crew[member];
            if (actor.Condition != Condition.Active || actor.Family == Cars[car].Family || rides[member].Car >= 0 && (rides[member].Phase != RidePhase.Seated || rides[member].Down) || !Armed(member) || Foe(member) >= 0 || actor.Stance == Stance.HoldFire) return false;
            if (Clock.Ticks < Fighters[member].NextShot || AtPeace(actor.Family, Cars[car].Family) || actor.Location.Distance(Motions[CarVehicle(car)].Location) > (Jobs?.GunReach ?? 14)) return false;
            return Reason(member, car);
        }

        private bool Reason(int member, int car)
        {
            ref var actor = ref Crew[member];
            bool hunting = Hunting(member);
            if (rides[member].Car >= 0 && !hunting) return false;           // from a window only the target counts, nobody opens fire in passing
            if (OnGuard(member, car)) return true;
            int site = actor.Destination;
            bool fighting = site >= 0 && Contested(site) && Ready(member, site) && Nearest(member, site) < 0;
            for (int j = 0; j < rides.Length; j++)
            {
                if (rides[j].Car != car) continue;
                if (hunting && Tasks[member].Who == j) return true;
                // Reinforcements for the other side of a fight at this door.
                if (fighting && Crew[j].Destination == site && Crew[j].Order is Order.Takeover or Order.Guard) return true;
                if (Grudge != null && Grudge[actor.Family] == j && !actor.Travelling && actor.Order is Order.Guard or Order.Move) return true;
            }
            return false;
        }

        // A kill or a beating is ordered for somebody. Bullets stop a car, fists do not.
        private bool Hunting(int member) => Tasks != null && Tasks[member].Active && Tasks[member].Aim == Aim.Person && Tasks[member].Kind is JobKind.Kill or JobKind.BeatUp;

        // In a war a guard at the door does not let the enemy drive by. In peace, and while people only dislike each other, nobody shoots first.
        private bool OnGuard(int member, int car)
        {
            ref var actor = ref Crew[member];
            if (CarBook.PostReach <= 0 || actor.Travelling || actor.Order == Order.Job || Relation(actor.Family, Cars[car].Family).State != Accord.War) return false;
            if (Clock.Ticks < ambushes[actor.Family].Next && !(ambushes[actor.Family].Car == car && Clock.Ticks < ambushes[actor.Family].Until)) return false;
            return AtPost(member);
        }

        // Beside a door of the own family, or of a place it is about to take.
        private bool AtPost(int member)
        {
            ref var actor = ref Crew[member];
            for (int s = 0; s < Catalog.Length; s++)
                if ((Buildings[s].Owner == actor.Family || Challenger[s] == actor.Family || s == actor.Home) && Catalog[s].Door.Distance(actor.Location) < CarBook.PostReach) return true;
            for (int m = Catalog.Length; Marks != null && m < Marks.Length; m++)
                if (Marks[m].Protector == actor.Family && Marks[m].Door.Distance(actor.Location) < CarBook.PostReach) return true;
            return false;
        }

        // Guards fire at one car until it is gone, and then the street stays quiet for a while.
        private void NoteAmbush(int member, int car)
        {
            int now = (int)Clock.Ticks;
            ref var ambush = ref ambushes[Crew[member].Family];
            if (now < ambush.Next || !OnGuard(member, car)) return;
            ambush = new Ambush { Car = car, Until = now + CarBook.FleeTicks, Next = now + CarBook.PostRest / 2 + (int)(CarBook.PostRest * (Noise(now * 7 + member) + 1) * .5f) };
        }

        private struct Ambush { internal int Car, Until, Next; }
        private Ambush[] ambushes;                  // one per family

        // Shooting out of a moving car at a moving car is mostly noise.
        private int AimAt(int member, int car)
        {
            int percent = CarBook.HitPercent - (int)(CarBook.SpeedPercent * Math.Abs(Motions[CarVehicle(car)].Speed));
            if (rides[member].Car < 0) return percent;
            return Math.Min(percent, rides[member].Seat == 0 ? CarBook.ChasePercent / 2 : CarBook.ChasePercent);
        }

        /// <summary>Whether a soldier can be sent after a car. A car cannot be hated, so the job is aimed at the driver, or at whoever sits in it, or at the one with the keys.</summary>
        public Obstacle CheckCarTarget(int member, JobKind kind, int car)
        {
            if (Cars == null || (uint)car >= Cars.Length || Cars[car].Family < 0 || Cars[car].State is CarState.Wreck or CarState.Burning) return Obstacle.NoCar;
            int person = PersonOf(car);
            return person < 0 ? Obstacle.NobodyThere : CheckPerson(member, kind, person);
        }

        /// <summary>Send a soldier after a car. An armed one shoots at it, on foot or out of the own car.</summary>
        public Obstacle StartJobOnCar(int member, JobKind kind, int car)
        {
            var obstacle = CheckCarTarget(member, kind, car);
            return obstacle != Obstacle.None ? obstacle : StartJobOn(member, kind, PersonOf(car));
        }

        /// <summary>The person a job against a car is aimed at, or -1 when nobody belongs to it.</summary>
        public int PersonOf(int car)
        {
            if (Cars[car].Driver >= 0) return Cars[car].Driver;
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car) return i;
            return Cars[car].Keeper;
        }

        private void ShootCar(int member, int car)
        {
            ref var gun = ref Fighters[member];
            ref var motion = ref Motions[CarVehicle(car)];
            ref var trip = ref trips[car];
            int now = (int)Clock.Ticks, family = Crew[member].Family;
            // Whoever hunts somebody has begun the job with the first shot. Heat and witnesses count once.
            if (Hunting(member) && Tasks[member].Started == 0 && rides[Tasks[member].Who].Car == car) Begin(member, Tasks[member].Who);
            NoteAmbush(member, car);
            gun.Aim = motion.Location;
            gun.Shots++;
            gun.LastShot = now;
            gun.NextShot = now + NextShotDelay(member, Tactics.Interval);
            gun.Victim = -1;
            var from = Crew[member].Location;
            bool hit = Percentage(AimAt(member, car));
            float wide = hit ? 0 : 1.6f;
            gun.End = new System.Numerics.Vector3(motion.Location.X + motion.Facing.Z * wide, hit ? .9f : 1.7f, motion.Location.Z - motion.Facing.X * wide);
            gun.Contact = hit ? Contact.Steel : Contact.Miss;
            if (Jobs != null && Emergency != null) HearStreetShot(member, from);
            Cars[car].FleeUntil = now + CarBook.FleeTicks;
            trip.Shooter = member;
            if (!hit) return;
            int damage = Math.Max(1, Tactics.Damage * CarBook.ShotPercent / 100);
            CarHits[CarHitCount++ % CarHits.Length] = new CarHit { Car = car, Tick = now, Damage = damage, Shooter = member, From = from };
            if (Percentage(CarBook.WoundPercent)) WoundRider(member, car);
            HitCar(car, damage, family);
        }

        // Chances work without the job rules as well.
        private bool Percentage(int percent) => Jobs != null ? Roll(percent) : (Noise(CarHitCount * 71 + (int)Clock.Ticks * 13) + 1) * 50 < percent;

        private void WoundRider(int shooter, int car)
        {
            int pick = -1, seen = 0;
            for (int j = 0; j < rides.Length; j++)
                if (rides[j].Car == car && !rides[j].Down && (++seen == 1 || Percentage(100 / seen))) pick = j;
            if (pick < 0) return;
            ref var victim = ref Crew[pick];
            victim.Health -= Math.Max(1, (int)(Tactics.Damage * DoorShare));
            Fighters[pick].HitTick = (int)Clock.Ticks;
            Fighters[shooter].Victim = pick;
            if (victim.Health > 0) return;
            // The body stays on the seat until the car stands.
            victim.Health = 1;
            rides[pick].Down = true;
            rides[pick].Murdered = Tasks != null && Tasks[shooter].Active && Tasks[shooter].Kind == JobKind.Kill && Tasks[shooter].Aim == Aim.Person && Tasks[shooter].Who == pick;
        }

        // Passengers lean out of the window. It is hard to hit anything from a moving car.
        private void ShootBack(int car)
        {
            int target = trips[car].Shooter, now = (int)Clock.Ticks;
            if (target < 0 || Crew[target].Condition != Condition.Active || rides[target].Car >= 0 || AtPeace(Crew[target].Family, Cars[car].Family)) return;
            var at = Motions[CarVehicle(car)].Location;
            if (at.Distance(Crew[target].Location) > (Jobs?.GunReach ?? 14)) return;
            for (int j = 0; j < rides.Length; j++)
            {
                if (rides[j].Car != car || rides[j].Seat == 0 || rides[j].Phase != RidePhase.Seated || rides[j].Down || !Armed(j) || Crew[j].Stance == Stance.HoldFire || now < Fighters[j].NextShot) continue;
                ref var gun = ref Fighters[j];
                gun.Aim = Crew[target].Location;
                gun.Shots++;
                gun.LastShot = now;
                gun.NextShot = now + NextShotDelay(j, Tactics.Interval);
                bool hit = Percentage(CarBook.ReturnPercent);
                gun.Victim = hit ? target : -1;
                gun.Contact = hit ? Contact.Torso : Contact.Miss;
                gun.End = new System.Numerics.Vector3(gun.Aim.X, hit ? 1.2f : 2.1f, gun.Aim.Z);
                if (Jobs != null && Emergency != null) HearStreetShot(j, at);
                if (hit) { Hurt(target, Tactics.Damage); if (Crew[target].Condition != Condition.Active) return; }
            }
        }

        // ---------------------------------------------------------------- damage
        private void HitCar(int car, int damage, int family)
        {
            ref var record = ref Cars[car];
            if (record.Family < 0 || record.State is CarState.Burning or CarState.Wreck) return;
            record.Health = Math.Max(0, record.Health - damage);
            if (family >= 0) trips[car].Blame = family;
            if (record.Health > 0) return;
            int now = (int)Clock.Ticks;
            record.State = CarState.Burning;
            record.Since = now;
            record.Until = record.BlastTick = now + CarBook.BurnTicks;
            trips[car].Set = trips[car].Drop = trips[car].PullOver = false;
            if (record.Family == 0) News = "Our car is on fire. Everybody out!";
        }

        // Brake, jump out, run. Then the tank goes up.
        private void Burn(int car)
        {
            ref var motion = ref Motions[CarVehicle(car)];
            if (motion.Speed > .1f) Move(CarVehicle(car), 0, true, float.MaxValue);
            else
            {
                Stand(car);
                for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car && rides[i].Phase != RidePhase.GettingOut) GetOut(i, CarBook.HurryTicks);
            }
            if (Clock.Ticks >= Cars[car].BlastTick) BlowUp(car);
        }

        private void BlowUp(int car)
        {
            ref var record = ref Cars[car];
            int now = (int)Clock.Ticks, family = trips[car].Blame;
            var at = Motions[CarVehicle(car)].Location;
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car) { StepOut(i); }
            Stand(car);
            record.Health = 0;
            record.Keeper = record.Driver = -1;
            record.FleeUntil = 0;
            record.State = CarState.Wreck;
            record.Since = now;
            // A wreck on a crossing blocks two streets, so it is fetched first.
            record.Until = now + (OnCrossing(at) ? CarBook.WreckTicks / 3 : CarBook.WreckTicks);
            trips[car].Kerb = false;
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Condition == Condition.Active && rides[i].Car < 0 && Crew[i].Location.Distance(at) < CarBook.BlastRadius) Hurt(i, CarBook.BlastDamage);
            for (int r = 0; town != null && r < Residents.Length; r++)
                if (Residents[r].Place is Whereabouts.Street or Whereabouts.Fleeing && Residents[r].Location.Distance(at) < CarBook.BlastRadius) Strike(r, CarBook.BlastDamage, true);
            if (family >= 0 && Marks != null)
                for (int m = 0; m < Marks.Length; m++) if (Marks[m].Door.Distance(at) < CarBook.BlastRadius + 4) Frighten(m, family, BlastFear);
            AddHeat(family, CarBook.BlastHeat);
            if (family >= 0 && Marks != null && Emergency != null) Alarm(MarkNear(at), family, trips[car].Shooter >= 0 && Crew[trips[car].Shooter].Family == family ? trips[car].Shooter : -1, JobKind.Bomb, -1, at);
            if (town != null) Scare(at, town.Hearing);
            BlastCars(at, CarBook.BlastRadius, CarBook.BlastDamage, family);
            if (record.Family == 0) News = "One of our cars blew up in the street!";
            else if (family == 0) News = "Their car went up in flames. The whole district heard it.";
        }

        /// <summary>An explosion damages every family car within reach.</summary>
        internal void BlastCars(Point at, float radius, int damage, int family)
        {
            for (int c = 0; Cars != null && Streets != null && c < Cars.Length; c++)
                if (Cars[c].Family >= 0 && Motions[CarVehicle(c)].Location.Distance(at) < radius + Streets.HalfWidth) HitCar(c, damage, family);
        }

        // The place at the kerb and the place in the garage are free again.
        private void TowAway(int car)
        {
            Cars[car] = EmptyPlace();
            trips[car] = NoTrip();
            Motions[CarVehicle(car)].Path = null;
        }

        // ---------------------------------------------------------------- hunters
        // The victim sits in a car. A gunman shoots at it, everybody else goes where it is going and waits.
        private void Chase(int member, int person)
        {
            ref var actor = ref Crew[member];
            int car = rides[person].Car;
            var at = Motions[CarVehicle(car)].Location;
            bool gun = Hunting(member) && Armed(member);
            if (rides[member].Car < 0 && gun && actor.Location.Distance(at) < Jobs.GunReach)
            {
                actor.Travelling = false;
                actor.Goal = actor.Location;
                return;
            }
            actor.Goal = trips[car].Set ? trips[car].Spot : at;
            actor.Travelling = rides[member].Car >= 0 || actor.Location.Distance(actor.Goal) > 3;
        }
    }
}
