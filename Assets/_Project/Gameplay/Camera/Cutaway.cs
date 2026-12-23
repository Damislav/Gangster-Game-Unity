using System.Collections.Generic;
using Rossi.Bridge;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>How houses in front of the camera behave. Later the player will choose this in the options, like walls in The Sims.</summary>
    public enum HouseView
    {
        /// <summary>Every house stays complete. The camera finds a clear view by itself.</summary>
        Whole,
        /// <summary>Houses in front of the camera are cut down to a low base.</summary>
        Cut
    }

    /// <summary>
    /// Opens the view when a house stands between the camera and the street. The house is cut like an architect's model:
    /// it dissolves from the roof down to a low dark base, and grows back when it is no longer in the way.
    /// Shadows never change, so the light on the street does not jump.
    /// </summary>
    public sealed class Cutaway : MonoBehaviour
    {
        [Header("Choice"), SerializeField, Tooltip("How houses in front of the camera behave. Look inside always opens the chosen business.")] private HouseView houses = HouseView.Whole;
        [Header("What is in the way"), SerializeField, Tooltip("Width of the cleared view in metres.")] private float clearance = 3.4f;
        [SerializeField, Tooltip("Height above the street that must stay visible.")] private float eye = 1.6f;
        [SerializeField, Tooltip("Seconds before a house that is no longer in the way starts to grow back. Stops flicker while the camera moves.")] private float linger = .55f;
        [Header("The cut"), SerializeField, Tooltip("Tallest base that stays standing, in metres.")] private float tallestBase = 2.5f;
        [SerializeField, Tooltip("Lowest base, used when the view is nearly level.")] private float lowestBase = .35f;
        [SerializeField, Tooltip("Seconds to open a house.")] private float opening = .38f;
        [SerializeField, Tooltip("Seconds to grow back.")] private float closing = .6f;
        [SerializeField, Tooltip("Width of the dissolving edge while the cut moves, in metres.")] private float edge = 1.1f;
        [Header("Materials"), SerializeField, Tooltip("House materials. Filled by Rossi/Kit/Build cutaway materials.")] private Material[] whole = { };
        [SerializeField, Tooltip("The same materials with the cutaway shader, in the same order.")] private Material[] cut = { };

        [SerializeField, Tooltip("Flat dark square that closes the cut, one metre wide.")] private GameObject section;

        private sealed class House
        {
            internal Renderer[] Parts;
            internal Material[][] Own, Open;        // materials of every part, untouched and with the cutaway shader
            internal Bounds Footprint;
            internal Transform Lid;                 // dark section that sinks with the cut, or null
            internal float Top, Base, Amount;       // roof height, height of the cut when fully open, 0 whole to 1 open
            internal float Until;                   // the house is in the way until this moment
            internal bool Dressed;                  // wears the cutaway materials right now
            internal bool Enterable;                // upper floors of a business with rooms below
        }

        private static readonly int cutHeight = Shader.PropertyToID("_CutHeight"), cutBand = Shader.PropertyToID("_CutBand");
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] around = new Collider[24];
        private readonly Dictionary<Collider, House> known = new();     // every house is examined once, then reused
        private readonly Dictionary<GameObject, House> roofs = new();
        private readonly List<House> moving = new();
        private readonly Stack<Transform> lids = new();
        private readonly Dictionary<Material, Material> twin = new();
        private MaterialPropertyBlock block;
        private Vector3 lastCamera;                 // for the speed of the camera

        /// <summary>Store matching material lists from the authoring tool.</summary>
        public void Wire(Material[] normal, Material[] cutaway, GameObject lid)
        {
            whole = normal; cut = cutaway; section = lid;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            for (int i = 0; i < whole.Length; i++) if (whole[i]) twin[whole[i]] = cut[i];
        }

        private void OnDisable()
        {
            foreach (var house in moving)
            {
                house.Amount = 0;
                foreach (var part in house.Parts) if (!part) return;        // the scene is closing, nothing is left to restore
                Dress(house, false);
            }
            moving.Clear();
        }

        /// <summary>Clear the line between a street point and the camera.</summary>
        /// <param name="open">False at eye level, where the camera stays in front of the walls instead.</param>
        public void Clear(Vector3 focus, Vector3 camera, bool open = true)
        {
            // A fast zoom reaches a house before it has opened, so the search runs where the camera will be by then.
            float dt = Mathf.Max(Time.unscaledDeltaTime, .001f);
            var ahead = camera + Vector3.ClampMagnitude((camera - lastCamera) / dt * opening, 30);
            ahead.y = Mathf.Max(ahead.y, eye);
            lastCamera = camera;
            if (open && houses == HouseView.Cut)
            {
                Find(focus, camera);
                Find(focus, ahead);
                Inside(camera);
            }
            for (int i = moving.Count - 1; i >= 0; i--)
                if (!Step(moving[i])) moving.RemoveAt(i);
        }

        /// <summary>Lift the upper floors off an enterable building, or put them back. Returns false while nothing of them is visible.</summary>
        public bool Lift(GameObject roof, bool off)
        {
            var house = Floors(roof);
            if (off) Open(house, .1f);
            return house.Amount < 1;
        }

        // The rooms below are the point of this view, so the cut goes all the way down to their ceiling.
        private House Floors(GameObject roof)
        {
            if (roofs.TryGetValue(roof, out var house)) return house;
            roofs[roof] = house = Examine(roof);
            house.Base = house.Parts[0].bounds.min.y - .05f;
            house.Enterable = true;
            return house;
        }

        // Only houses have both a collider and detail levels on the same object. Cars and shops are left alone.
        private House Recognise(Collider wall)
        {
            if (wall.bounds.size.y < 6) return null;
            if (wall.TryGetComponent(out LODGroup model))
            {
                var house = Examine(model.gameObject);
                house.Footprint = wall.bounds;
                return house;
            }
            var front = wall.GetComponentInParent<Front>();
            return front && front.roof && wall.transform.IsChildOf(front.roof.transform) ? Floors(front.roof) : null;
        }

        private void Find(Vector3 focus, Vector3 camera)
        {
            var from = focus + Vector3.up * eye;
            var axis = camera - from;
            float distance = axis.magnitude;
            int found = Physics.SphereCastNonAlloc(from, clearance * .5f, axis / distance, hits, distance, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++) Blocked(hits[i].collider, hits[i].distance > 0 ? hits[i].point.y : from.y + axis.y / distance * hits[i].distance);
            // A cast ignores walls that already contain its start, so check the camera itself as well.
            found = Physics.OverlapSphereNonAlloc(camera, clearance, around, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++) Blocked(around[i], tallestBase + 1);
        }

        // From within, a house is only floating window frames. It has to be open already, also at eye level.
        private void Inside(Vector3 camera)
        {
            int found = Physics.OverlapSphereNonAlloc(camera, .3f, around, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++)
            {
                Blocked(around[i], tallestBase + 1);
                if (known.TryGetValue(around[i], out var house) && house != null) house.Amount = 1;
            }
        }

        private void Blocked(Collider wall, float sight)
        {
            if (!known.TryGetValue(wall, out var house)) known[wall] = house = Recognise(wall);
            if (house == null) return;
            if (house.Enterable) { Open(house, linger); return; }
            // The base stays below the line of sight, so it never hides the people it was opened for.
            float height = Mathf.Clamp(sight - clearance * .5f - .4f, lowestBase, tallestBase);
            house.Base = house.Until > Time.unscaledTime ? Mathf.Min(house.Base, height) : height;
            Open(house, linger);
        }

        private void Open(House house, float seconds)
        {
            house.Until = Time.unscaledTime + seconds;
            if (!moving.Contains(house)) moving.Add(house);
        }

        private House Examine(GameObject model)
        {
            var parts = model.GetComponentsInChildren<Renderer>(true);
            var house = new House { Parts = parts, Own = new Material[parts.Length][], Open = new Material[parts.Length][] };
            for (int i = 0; i < parts.Length; i++)
            {
                house.Own[i] = parts[i].sharedMaterials;
                house.Open[i] = System.Array.ConvertAll(house.Own[i], Twin);
                house.Top = Mathf.Max(house.Top, parts[i].bounds.max.y);
            }
            return house;
        }

        private Material Twin(Material source) => source && twin.TryGetValue(source, out var other) ? other : source;

        // Returns false once the house is whole again.
        private bool Step(House house)
        {
            bool blocked = house.Until > Time.unscaledTime;
            float before = house.Amount;
            house.Amount = Mathf.MoveTowards(house.Amount, blocked ? 1 : 0, Time.unscaledDeltaTime / (blocked ? opening : closing));
            if (house.Amount <= 0)
            {
                Dress(house, false);
                return false;
            }
            Dress(house, true);
            bool still = Mathf.Approximately(before, house.Amount);
            // The edge starts above the chimney and ends at the base. It is only soft while it moves.
            float height = Mathf.Lerp(house.Top + .1f, house.Base, Mathf.SmoothStep(0, 1, house.Amount));
            block.SetFloat(cutHeight, height);
            block.SetFloat(cutBand, still ? 0 : edge * Mathf.Clamp01(Mathf.Min(house.Amount, 1 - house.Amount) * 6));
            foreach (var part in house.Parts) part.SetPropertyBlock(block);
            if (house.Lid) house.Lid.position = new Vector3(house.Footprint.center.x, Mathf.Min(height, house.Footprint.max.y) - .03f, house.Footprint.center.z);
            return true;
        }

        private void Dress(House house, bool open)
        {
            if (house.Dressed == open) return;
            house.Dressed = open;
            for (int i = 0; i < house.Parts.Length; i++)
            {
                house.Parts[i].sharedMaterials = open ? house.Open[i] : house.Own[i];
                if (!open) house.Parts[i].SetPropertyBlock(null);
            }
            if (!section || house.Enterable) return;
            if (!open)
            {
                house.Lid.gameObject.SetActive(false);
                lids.Push(house.Lid);
                house.Lid = null;
                return;
            }
            house.Lid = lids.Count > 0 ? lids.Pop() : Instantiate(section, transform).transform;
            house.Lid.localScale = new Vector3(house.Footprint.size.x - .1f, 1, house.Footprint.size.z - .1f);     // inside the walls
            house.Lid.gameObject.SetActive(true);
        }
    }
}
