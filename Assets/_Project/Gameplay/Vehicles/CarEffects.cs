using Breakwater;
using Rossi.Data;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Sparks, holes, broken glass, tyre marks, explosions and flying parts of the family cars.
    /// Everything comes from pools made at the start, so a chase never allocates.
    /// </summary>
    internal sealed class CarEffects
    {
        private const int Blasts = 3;               // explosions on screen at the same time
        private const float FlashSeconds = .55f, SinkSeconds = 2.5f;

        // Marks on the street or on a car, reused oldest first.
        private sealed class Marks
        {
            internal readonly DecalProjector[] Pool;
            internal readonly float[] Born;
            private readonly Transform home;
            private readonly float opacity;
            private int next;

            internal Marks(GameObject prefab, Transform parent, int count)
            {
                home = parent;
                Pool = new DecalProjector[prefab ? count : 0];
                Born = new float[Pool.Length];
                opacity = prefab ? prefab.GetComponent<DecalProjector>().fadeFactor : 1;
                for (int i = 0; i < Pool.Length; i++)
                {
                    Pool[i] = Object.Instantiate(prefab, parent).GetComponent<DecalProjector>();
                    Pool[i].gameObject.SetActive(false);
                }
            }

            internal Transform Stamp(Transform parent, Vector3 at, Quaternion turn)
            {
                if (Pool.Length == 0) return null;
                int i = next = (next + 1) % Pool.Length;
                var mark = Pool[i];
                mark.transform.SetParent(parent ? parent : home, true);
                mark.transform.SetPositionAndRotation(at, turn);
                mark.fadeFactor = opacity;
                mark.gameObject.SetActive(true);
                Born[i] = Time.time;
                return mark.transform;
            }

            internal void Fade(float seconds)
            {
                for (int i = 0; i < Pool.Length; i++)
                {
                    if (!Pool[i].gameObject.activeSelf) continue;
                    float left = seconds - (Time.time - Born[i]);
                    if (left < 8) Pool[i].fadeFactor = opacity * Mathf.Clamp01(left / 8);
                    if (left <= 0) Pool[i].gameObject.SetActive(false);
                }
            }

            // Holes leave with the car they are in.
            internal void Clear(Transform parent)
            {
                foreach (var mark in Pool)
                {
                    if (mark.transform.parent != parent) continue;
                    mark.gameObject.SetActive(false);
                    mark.transform.SetParent(home, false);
                }
            }
        }

        private readonly LittleItaly city;
        private readonly GarageSO book;
        private readonly Marks holes, skids, scorches;
        private readonly ParticleSystem spark, glass;
        private readonly ParticleSystem[] blasts = new ParticleSystem[Blasts];
        private readonly Light[] flashes = new Light[Blasts];
        private readonly float[] blastAt = new float[Blasts];
        private readonly Rigidbody[] debris;
        private readonly MeshFilter[] shapes;
        private readonly MeshRenderer[] looks;
        private readonly BoxCollider[] boxes;
        private readonly ParticleSystem[] trails;
        private readonly float[] thrownAt;
        private int nextBlast, nextPart;

        internal CarEffects(LittleItaly city, GarageSO book, Transform parent)
        {
            (this.city, this.book) = (city, book);
            holes = new Marks(book.hole, parent, book.mostHoles);
            skids = new Marks(book.skid, parent, book.mostSkids);
            scorches = new Marks(book.scorch, parent, Blasts);
            spark = book.spark ? Object.Instantiate(book.spark, parent) : null;
            glass = book.glass ? Object.Instantiate(book.glass, parent) : null;
            for (int i = 0; i < Blasts && book.blast; i++)
            {
                blasts[i] = Object.Instantiate(book.blast, parent).GetComponent<ParticleSystem>();
                flashes[i] = blasts[i].GetComponentInChildren<Light>(true);
                blasts[i].gameObject.SetActive(false);
                blastAt[i] = -100;
            }
            int count = book.debris ? book.mostDebris : 0;
            debris = new Rigidbody[count];
            shapes = new MeshFilter[count];
            looks = new MeshRenderer[count];
            boxes = new BoxCollider[count];
            trails = new ParticleSystem[count];
            thrownAt = new float[count];
            for (int i = 0; i < count; i++)
            {
                debris[i] = Object.Instantiate(book.debris, parent);
                shapes[i] = debris[i].GetComponent<MeshFilter>();
                looks[i] = debris[i].GetComponent<MeshRenderer>();
                boxes[i] = debris[i].GetComponent<BoxCollider>();
                trails[i] = debris[i].GetComponentInChildren<ParticleSystem>(true);
                debris[i].gameObject.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- bullets
        /// <summary>A bullet hits sheet metal: sparks and a hole that stays in the car.</summary>
        internal void Hit(FamilyCar car, Vector3 at, Vector3 normal)
        {
            if (spark)
            {
                spark.transform.SetPositionAndRotation(at, Quaternion.LookRotation(normal));
                spark.Play(true);
            }
            holes.Stamp(car.Chassis, at + normal * .05f, Quaternion.LookRotation(-normal, Random.onUnitSphere));
            city.Sound.Play(Soundstage.Cue.Reload, at, .16f);
        }

        /// <summary>A window breaks.</summary>
        internal void Shatter(FamilyCar car, int pane)
        {
            if (!car.Break(pane, out var at) || !glass) return;
            glass.transform.position = at;
            glass.Play(true);
        }

        /// <summary>One piece of a tyre mark.</summary>
        internal void Skid(Vector3 at, Vector3 forward)
        {
            at.y = LittleItaly.Pavement(at.x, at.z) + .1f;
            skids.Stamp(null, at, Quaternion.LookRotation(Vector3.down, forward));
        }

        // ---------------------------------------------------------------- explosion
        /// <summary>The car blows up: flash, fire, smoke, burned ground, and its parts fly through the street.</summary>
        internal void Explode(FamilyCar car, CarSO model, Vector3 speed)
        {
            var at = car.transform.position;
            int k = nextBlast = (nextBlast + 1) % Blasts;
            if (blasts[k])
            {
                blasts[k].gameObject.SetActive(true);
                blasts[k].transform.SetPositionAndRotation(at + Vector3.up * .7f, Quaternion.identity);
                blasts[k].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                blasts[k].Play(true);
            }
            blastAt[k] = Time.time;
            scorches.Stamp(null, at + Vector3.up * .5f, Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward));
            for (int i = 0; i < car.Panes; i++) Shatter(car, i);
            // Fewer flying parts on a small machine. The body limit of the graphics menu is the best measure of what it can simulate.
            int budget = city.graphics ? Mathf.Clamp(city.graphics.Current.ragdolls * 3, 4, 64) : 64;
            foreach (var part in car.Parts) if (budget-- > 0) Throw(car, part, model.burst, at, speed);
            holes.Clear(car.Chassis);
            car.Burst();
            city.Boom(at);
        }

        private void Throw(FamilyCar car, in FamilyCar.Loose part, float burst, Vector3 centre, Vector3 speed)
        {
            if (debris.Length == 0) return;
            var look = part.part.GetComponentInChildren<MeshRenderer>();
            if (!look) return;
            int i = nextPart = (nextPart + 1) % debris.Length;
            var body = debris[i];
            var mesh = look.GetComponent<MeshFilter>().sharedMesh;
            body.gameObject.SetActive(true);
            body.transform.SetPositionAndRotation(look.transform.position, look.transform.rotation);
            shapes[i].sharedMesh = mesh;
            looks[i].sharedMaterials = car.Burned(look);
            boxes[i].center = mesh.bounds.center;
            boxes[i].size = Vector3.Max(mesh.bounds.size * .94f, Vector3.one * .05f);
            body.isKinematic = false;
            body.position = look.transform.position;
            body.rotation = look.transform.rotation;
            body.mass = part.mass;
            body.ResetCenterOfMass();
            body.ResetInertiaTensor();
            var away = body.worldCenterOfMass - centre;
            away.y = 0;
            away = (away.sqrMagnitude > .01f ? away.normalized : Random.onUnitSphere) + Random.insideUnitSphere * .35f;
            away.y = Random.Range(.75f, 1.5f);
            body.linearVelocity = speed * .6f + away * burst * part.lift * Random.Range(.75f, 1.2f);
            body.angularVelocity = Random.insideUnitSphere * 11;
            thrownAt[i] = Time.time;
            if (trails[i]) { trails[i].transform.localPosition = mesh.bounds.center; trails[i].Clear(true); trails[i].Play(true); }
        }

        // ---------------------------------------------------------------- every frame
        /// <summary>Light of the explosions, fading marks and parts that sink away.</summary>
        internal void Draw(float dt)
        {
            for (int k = 0; k < Blasts; k++)
            {
                float age = Time.time - blastAt[k];
                if (flashes[k])
                {
                    bool lit = age < FlashSeconds;
                    if (flashes[k].enabled != lit) flashes[k].enabled = lit;
                    // At its brightest in the first moment, then the glow of the fireball.
                    if (lit) flashes[k].intensity = book.flash * Mathf.Pow(city.LampPower, FamilyCar.FireInDaylight) * Mathf.Pow(1 - age / FlashSeconds, 2.2f);
                }
                if (age > 20 && blasts[k] && blasts[k].gameObject.activeSelf) blasts[k].gameObject.SetActive(false);
            }
            skids.Fade(book.markSeconds);
            scorches.Fade(book.markSeconds * 2);
            for (int i = 0; i < debris.Length; i++) Settle(i, dt);
        }

        private void Settle(int i, float dt)
        {
            if (!debris[i].gameObject.activeSelf) return;
            float age = Time.time - thrownAt[i];
            if (age > 4 && trails[i] && trails[i].isEmitting) trails[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (age < book.debrisSeconds) return;
            debris[i].isKinematic = true;
            debris[i].transform.position += Vector3.down * (.45f * dt);
            if (age > book.debrisSeconds + SinkSeconds) debris[i].gameObject.SetActive(false);
        }

        /// <summary>Remove the holes of a car that is replaced or repaired.</summary>
        internal void Mend(FamilyCar car) => holes.Clear(car.Chassis);
    }
}
