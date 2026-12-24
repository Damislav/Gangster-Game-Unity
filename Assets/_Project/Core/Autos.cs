using System;

namespace MafiaSim.Core
{
    /// <summary>What a family car is doing.</summary>
    public enum CarState
    {
        /// <summary>Empty at the kerb.</summary>
        Parked,
        /// <summary>Somebody opens the door and gets in. Lasts from Since to Until.</summary>
        Boarding,
        /// <summary>On the road.</summary>
        Driving,
        /// <summary>Standing, somebody gets out. Lasts from Since to Until.</summary>
        Leaving,
        /// <summary>On fire. It explodes at Until.</summary>
        Burning,
        /// <summary>Burned out. It is towed away at Until.</summary>
        Wreck
    }

    /// <summary>One model of car. Speeds in metres per second, times in ticks.</summary>
    public readonly struct CarDef
    {
        public readonly string Name;
        public readonly int Price, Seats, Health;
        /// <summary>Calm driving: top speed, acceleration, braking and sideways grip.</summary>
        public readonly float Speed, Pull, Brake, Grip;
        /// <summary>The same values are multiplied by this while somebody shoots at the car.</summary>
        public readonly float Flight;

        /// <summary>Defines one model.</summary>
        public CarDef(string name, int price, int seats, int health, float speed, float pull, float brake, float grip, float flight)
        {
            Name = name; Price = price; Seats = seats; Health = health; Speed = speed; Pull = pull; Brake = brake; Grip = grip; Flight = flight;
        }
    }

    /// <summary>One car of a family. Its position is <see cref="DistrictSimulation.CarMotion"/>.</summary>
    public struct CarRecord
    {
        /// <summary>Index into <see cref="CarRules.Models"/> and the family that owns it. A family of -1 marks an empty place in the garage.</summary>
        public int Model, Family;
        /// <summary>Soldier who has the keys, or -1.</summary>
        public int Keeper;
        /// <summary>Soldier behind the wheel, or -1.</summary>
        public int Driver;
        public int Health;
        public CarState State;
        /// <summary>Tick at which the state began and the tick at which it ends. Until is 0 when it has no fixed end.</summary>
        public int Since, Until;
        /// <summary>The driver flees until this tick: faster, over red lights, with squealing tyres.</summary>
        public int FleeUntil;
        /// <summary>Tick of the explosion, or 0.</summary>
        public int BlastTick;
    }

    /// <summary>A bullet that hit a car, for sparks, holes and glass. Kept in a fixed ring.</summary>
    public struct CarHit
    {
        public int Car, Tick, Damage, Shooter;
        /// <summary>Where the shot came from.</summary>
        public Point From;
    }

    /// <summary>What a soldier is doing in or at a car.</summary>
    public enum RidePhase { OnFoot, GettingIn, Seated, GettingOut }

    /// <summary>Family cars: garage, driving, damage and repair. Times are in ticks, distances in metres.</summary>
    public sealed partial class CarRules
    {
        public CarDef[] Models;
        /// <summary>Model of the cars each family owns at the start, one array per family.</summary>
        public int[][] Starting;
        /// <summary>Most cars per family.</summary>
        public int Most = 3;
        /// <summary>Time to get in and to get out, and to jump out of a burning car.</summary>
        public int BoardTicks = 44, LeaveTicks = 36, HurryTicks = 14;
        /// <summary>Trips shorter than this are walked.</summary>
        public float WalkLimit = 26;
        /// <summary>Mates this close to the car ride along, and the driver waits this long for them.</summary>
        public float JoinReach = 18;
        /// <inheritdoc cref="JoinReach"/>
        public int WaitTicks = 120;

        /// <summary>The driver flees this long after the last shot, and then needs this long to calm down.</summary>
        public int FleeTicks = 160, CalmTicks = 100;
        /// <summary>Metres a frightened driver weaves to each side.</summary>
        public float Nerves = .2f;

        /// <summary>Chance that a shot hits a standing car, and what every metre per second of speed takes away from it.</summary>
        public int HitPercent = 78, SpeedPercent = 3;
        /// <summary>Damage of a bullet to the car, in percent of the damage to a person.</summary>
        public int ShotPercent = 220;
        /// <summary>Chance that a hit also wounds somebody inside, and that somebody inside hits when shooting back.</summary>
        public int WoundPercent = 12, ReturnPercent = 30;
        /// <summary>In a war armed guards shoot at enemy cars when they stand this close to a door of their own family or one under attack. Zero switches it off.</summary>
        public float PostReach = 7;
        /// <summary>Ticks before the guards of a family open fire on another car again. A shooting at every passing car would be a massacre.</summary>
        public int PostRest = 12000;
        /// <summary>Chance that a hunter hits another car out of the own car. The driver has only one hand free and reaches half of it.</summary>
        public int ChasePercent = 45;
        /// <summary>Below this health in percent the car limps, at this share of its speed.</summary>
        public int LimpPercent = 35;
        /// <inheritdoc cref="LimpPercent"/>
        public float LimpSpeed = .6f;

        /// <summary>From the first flames to the explosion, and from the explosion to the tow truck.</summary>
        public int BurnTicks = 100, WreckTicks = 1200;
        /// <summary>Reach and damage of the explosion, and the heat for whoever caused it.</summary>
        public float BlastRadius = 6;
        /// <inheritdoc cref="BlastRadius"/>
        public int BlastDamage = 70, BlastHeat = 10;

        /// <summary>Dollars per point of health at the family's house, and ticks per point when the car just stands there and somebody has time.</summary>
        public int RepairPrice = 2, HomeRepairTicks = 80;
        /// <summary>Metres from the door that still count as standing at the house.</summary>
        public float HomeReach = 30;
        /// <summary>A car left standing in the middle of the road is brought home after this time.</summary>
        public int StrandTicks = 1200;
        /// <summary>Ticks between two looks of a rival into its garage, and the money it keeps when it buys a car.</summary>
        public int RivalTicks = 400, RivalReserve = 500;
        /// <summary>Middle of every vehicle that always stands at a kerb and is not part of the simulation. Set it before <see cref="DistrictSimulation.EnableStreets"/>, so nobody parks inside one.</summary>
        public Point[] Standing = Array.Empty<Point>();

        /// <summary>Reject values that could stall the garage.</summary>
        public void Validate()
        {
            if (Models == null || Models.Length == 0 || Most < 0 || Most > 8 || BoardTicks < 1 || LeaveTicks < 1 || HurryTicks < 1 || !(WalkLimit > 5) || !(JoinReach >= 0) || WaitTicks < 0 ||
                FleeTicks < 1 || CalmTicks < 1 || !(Nerves >= 0) || Nerves > .4f || BurnTicks < 1 || WreckTicks < 1 || !(BlastRadius >= 0) || RepairPrice < 0 || HomeRepairTicks < 1 || StrandTicks < 1 ||
                RivalTicks < 1 || !(LimpSpeed > 0) || !(PostReach >= 0) || PostRest < 0 || ChasePercent < 0 || ChasePercent > 100)
                throw new ArgumentException("Invalid garage. Check the garage asset.");
            foreach (var model in Models)
                if (model.Seats < 1 || model.Seats > 4 || model.Health < 1 || model.Price < 0 || !(model.Speed > 1) || !(model.Pull > 0) || !(model.Brake > 0) || !(model.Grip > 0) || !(model.Flight >= 1))
                    throw new ArgumentException("Invalid car " + model.Name + ". Check the car asset.");
            if (Starting == null) return;
            foreach (var list in Starting)
                foreach (int model in list ?? Array.Empty<int>()) if ((uint)model >= Models.Length) throw new ArgumentException("A family starts with an unknown car.");
        }
    }

    /// <summary>
    /// Family cars. A soldier with a car walks to it, gets in, drives, parks and gets out, for every errand and every job that is far enough.
    /// Optional: without <see cref="EnableCars"/> everybody walks.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        /// <summary>Tuning of the cars, or null.</summary>
        public CarRules CarBook { get; private set; }
        /// <summary>Every place in the garages, <see cref="CarRules.Most"/> per family. Null without cars.</summary>
        public CarRecord[] Cars { get; private set; }
        /// <summary>The last bullets that hit cars. <see cref="CarHitCount"/> counts all of them, so entry n is at n % length.</summary>
        public CarHit[] CarHits { get; private set; }
        /// <inheritdoc cref="CarHits"/>
        public int CarHitCount { get; private set; }

        /// <summary>Give the families their cars. Call once after <see cref="EnableWar"/> and before <see cref="EnableStreets"/>.</summary>
        public void EnableCars(CarRules rules)
        {
            if (CarBook != null || War == null || Streets != null) throw new ArgumentException("Cars need the family charter and come before the street grid.");
            rules.Validate();
            CarBook = rules;
            Cars = new CarRecord[Families.Length * rules.Most];
            for (int c = 0; c < Cars.Length; c++) Cars[c] = EmptyPlace();
            CarHits = new CarHit[64];
            OpenTrips();
        }

        private static CarRecord EmptyPlace() => new CarRecord { Family = -1, Keeper = -1, Driver = -1 };

        // The street grid is open: every family's first cars stand at the kerb near its house.
        private void OpenGarages()
        {
            ListKerbs();
            for (int f = 0; f < Families.Length; f++)
            {
                var models = CarBook.Starting != null && f < CarBook.Starting.Length ? CarBook.Starting[f] : null;
                for (int k = 0; models != null && k < models.Length && k < CarBook.Most; k++) Provide(f, models[k]);
            }
        }

        // ---------------------------------------------------------------- questions
        /// <summary>Entry of a family car in <see cref="Motions"/>.</summary>
        public int CarVehicle(int car) => Trucks.Length + 2 + car;
        /// <summary>Position, direction and speed of a family car. Only with a street grid.</summary>
        public ref readonly Motion CarMotion(int car) => ref Motions[CarVehicle(car)];
        /// <summary>Car a soldier has the keys for, or -1.</summary>
        public int CarOf(int member)
        {
            for (int c = 0; Cars != null && c < Cars.Length; c++) if (Cars[c].Family >= 0 && Cars[c].Keeper == member) return c;
            return -1;
        }
        /// <summary>Car a soldier is sitting in, getting into or getting out of, or -1.</summary>
        public int RideOf(int member) => rides == null ? -1 : rides[member].Car;
        /// <summary>Seat of a soldier in that car: 0 drives, 1 beside the driver, 2 behind on the kerb side, 3 behind the driver. -1 on foot.</summary>
        public int SeatOf(int member) => rides == null || rides[member].Car < 0 ? -1 : rides[member].Seat;
        /// <summary>Whether a soldier is getting in, sitting or getting out.</summary>
        public RidePhase PhaseOf(int member) => rides == null ? RidePhase.OnFoot : rides[member].Phase;
        /// <summary>Ticks at which this soldier began to get in or out, and at which it is done. Both keep their value while seated.</summary>
        public int RideSince(int member) => rides == null ? 0 : rides[member].Since;
        /// <inheritdoc cref="RideSince"/>
        public int RideUntil(int member) => rides == null ? 0 : rides[member].Until;
        /// <summary>Car a soldier is walking to in order to get in, or -1.</summary>
        public int WalkingToCar(int member) => rides == null ? -1 : rides[member].Heading;
        /// <summary>Somebody shoots at this car and the driver flees.</summary>
        public bool Fleeing(int car) => Cars[car].FleeUntil > Clock.Ticks;
        /// <summary>Health of a car in percent.</summary>
        public int CarHealth(int car) => Cars[car].Family < 0 ? 0 : Math.Max(0, Cars[car].Health * 100 / CarBook.Models[Cars[car].Model].Health);
        /// <summary>Soldiers in a car, also those getting in or out.</summary>
        public int Riders(int car)
        {
            int count = 0;
            for (int i = 0; rides != null && i < rides.Length; i++) if (rides[i].Car == car) count++;
            return count;
        }

        private bool Drivable(int car) => Cars[car].Family >= 0 && Cars[car].Health > 0 && Cars[car].State is not (CarState.Burning or CarState.Wreck);

        // ---------------------------------------------------------------- keys
        /// <summary>
        /// First reason why a soldier cannot take the keys of a car, or None. NoCar: the place is empty or the car is a wreck.
        /// WrongPlace: it belongs to another family. CarTaken: somebody else is sitting in it.
        /// </summary>
        public Obstacle CheckCar(int member, int car)
        {
            if (Cars == null || Result != Outcome.Playing || (uint)member >= Crew.Length || Crew[member].Condition != Condition.Active) return Obstacle.Unavailable;
            if (car == -1) return Obstacle.None;
            if ((uint)car >= Cars.Length || !Drivable(car)) return Obstacle.NoCar;
            if (Cars[car].Family != Crew[member].Family) return Obstacle.WrongPlace;
            for (int i = 0; i < Crew.Length; i++) if (i != member && rides[i].Car == car) return Obstacle.CarTaken;
            return Obstacle.None;
        }

        /// <summary>Give a soldier the keys. A car of -1 takes them away. A parked car changes hands, and a soldier keeps only one key.</summary>
        public Obstacle AssignCar(int member, int car)
        {
            var obstacle = CheckCar(member, car);
            if (obstacle != Obstacle.None) return obstacle;
            for (int c = 0; c < Cars.Length; c++) if (Cars[c].Keeper == member) Cars[c].Keeper = -1;
            if (car >= 0) Cars[car].Keeper = member;
            return Obstacle.None;
        }

        // ---------------------------------------------------------------- buying and repair
        private int FreePlace(int family)
        {
            for (int c = family * CarBook.Most; c < (family + 1) * CarBook.Most; c++) if (Cars[c].Family < 0) return c;
            return -1;
        }

        /// <summary>First reason why a family cannot buy a car of this model, or None: GarageFull or NeedsMoney.</summary>
        public Obstacle CheckBuyCar(int family, int model)
        {
            if (Cars == null || Streets == null || Result != Outcome.Playing || (uint)family >= Families.Length || (uint)model >= CarBook.Models.Length) return Obstacle.Unavailable;
            if (FreePlace(family) < 0) return Obstacle.GarageFull;
            return Purse(family) < CarBook.Models[model].Price ? Obstacle.NeedsMoney : Obstacle.None;
        }

        /// <summary>Buy a car. It waits at the kerb of the family's house.</summary>
        public Obstacle BuyCar(int family, int model)
        {
            var obstacle = CheckBuyCar(family, model);
            if (obstacle != Obstacle.None) return obstacle;
            if (Provide(family, model) < 0) return Obstacle.GarageFull;
            Spend(family, CarBook.Models[model].Price);
            if (family == 0) News = "The " + CarBook.Models[model].Name + " is parked near the house. Give somebody the keys.";
            return Obstacle.None;
        }

        // A new car at a free kerb place near the house. Returns -1 when the whole district is parked up.
        private int Provide(int family, int model)
        {
            int car = FreePlace(family);
            if (car < 0 || !NearestKerb(HouseDoor(family), car, out var stop)) return -1;
            Cars[car] = new CarRecord { Model = model, Family = family, Keeper = -1, Driver = -1, Health = CarBook.Models[model].Health, Since = (int)Clock.Ticks };
            trips[car] = NoTrip();
            trips[car].Kerb = true;
            Park(CarVehicle(car), stop);
            ref var motion = ref Motions[CarVehicle(car)];
            var made = CarBook.Models[model];
            (motion.Pull, motion.Brake, motion.Grip, motion.Flight, motion.Nerves, motion.Fear) = (made.Pull, made.Brake, made.Grip, made.Flight, CarBook.Nerves, 0);
            return car;
        }

        private Point HouseDoor(int family) => Catalog[Crew[family * PlayerCount].Home].Door;
        private bool AtHouse(int car) => CarMotion(car).Location.Distance(HouseDoor(Cars[car].Family)) <= CarBook.HomeReach;

        /// <summary>Dollars for a complete repair.</summary>
        public int RepairCost(int car) => Cars[car].Family < 0 ? 0 : (CarBook.Models[Cars[car].Model].Health - Cars[car].Health) * CarBook.RepairPrice;

        /// <summary>
        /// First reason why a car cannot be repaired, or None. NoCar: empty place or wreck. Unavailable: nothing to repair. CarTaken: somebody is in it.
        /// WrongPlace: it does not stand at the family's house. NeedsMoney.
        /// </summary>
        public Obstacle CheckRepair(int car)
        {
            if (Cars == null || Streets == null || Result != Outcome.Playing || (uint)car >= Cars.Length || !Drivable(car)) return Obstacle.NoCar;
            if (RepairCost(car) == 0 && CarHealth(car) >= 100) return Obstacle.Unavailable;
            if (Cars[car].State != CarState.Parked) return Obstacle.CarTaken;
            if (!AtHouse(car)) return Obstacle.WrongPlace;
            return Purse(Cars[car].Family) < RepairCost(car) ? Obstacle.NeedsMoney : Obstacle.None;
        }

        /// <summary>Repair a car at the house for money. Without money it still gets better slowly while it stands there.</summary>
        public Obstacle Repair(int car)
        {
            var obstacle = CheckRepair(car);
            if (obstacle != Obstacle.None) return obstacle;
            Spend(Cars[car].Family, RepairCost(car));
            Cars[car].Health = CarBook.Models[Cars[car].Model].Health;
            return Obstacle.None;
        }

        // ---------------------------------------------------------------- rivals
        // Rivals hand out keys, mend and buy with the same calls as the player.
        private void RunGarage(int family)
        {
            int free = -1, owned = 0;
            for (int c = family * CarBook.Most; c < (family + 1) * CarBook.Most; c++)
            {
                if (Cars[c].Family < 0) continue;
                owned++;
                if (!Drivable(c)) continue;
                if (CarHealth(c) < 60 && Purse(family) > RepairCost(c) + CarBook.RivalReserve) Repair(c);
                if (Cars[c].Keeper < 0 && Riders(c) == 0) free = c;
            }
            if (free >= 0)
            {
                for (int i = (family + 1) * PlayerCount - 1; i >= family * PlayerCount; i--)
                    if (Crew[i].Condition == Condition.Active && Crew[i].Order != Order.Operate && CarOf(i) < 0) { AssignCar(i, free); return; }
                return;
            }
            // One car for every two soldiers is plenty.
            if (owned * 2 >= PlayerCount) return;
            int cheapest = 0;
            for (int m = 1; m < CarBook.Models.Length; m++) if (CarBook.Models[m].Price < CarBook.Models[cheapest].Price) cheapest = m;
            if (Purse(family) > CarBook.Models[cheapest].Price + CarBook.RivalReserve) BuyCar(family, cheapest);
        }
    }
}
