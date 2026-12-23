using Rossi.Data;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Pool of blood decals. Marks are reused oldest first, so a long fight never allocates or grows.
    /// The graphics menu sets the limit, the lifetime and the gore level.
    /// </summary>
    public sealed class BloodMarks : MonoBehaviour
    {
        [Header("Decals"), SerializeField, Tooltip("Projector prefab with the blood atlas.")] private DecalProjector mark;
        [SerializeField, Tooltip("Largest pool. The graphics menu can use fewer."), Range(8, 256)] private int capacity = 128;
        [Header("Pools"), SerializeField, Tooltip("Final width of a pool beneath a body in metres.")] private float poolWidth = 1.5f;
        [SerializeField, Tooltip("Seconds until a pool reaches its full width.")] private float poolSeconds = 16;
        [Header("Splatter"), SerializeField, Tooltip("Width of a splatter in metres.")] private float splashWidth = .85f;
        [SerializeField, Tooltip("How far behind the target a wall can catch blood.")] private float wallReach = 2.6f;

        private const float Depth = .5f;            // thickness of the projection box
        private DecalProjector[] marks;
        private float[] born, width;
        private bool[] grows;
        private int next, limit;
        private float seconds = 180;
        private Gore gore = Gore.High;

        /// <summary>Assign the projector prefab from the authoring tool.</summary>
        public void Wire(DecalProjector prefab) => mark = prefab;

        /// <summary>The projector prefab. Chalk outlines copy it, so they render exactly like the blood on the same ground.</summary>
        internal DecalProjector Template => mark;

        private void Awake()
        {
            marks = new DecalProjector[capacity];
            born = new float[capacity];
            width = new float[capacity];
            grows = new bool[capacity];
            for (int i = 0; i < capacity; i++)
            {
                marks[i] = Instantiate(mark, transform);
                marks[i].gameObject.SetActive(false);
            }
            limit = capacity;
        }

        /// <summary>Use the player's gore choices.</summary>
        public void Configure(in GraphicsChoices choices)
        {
            gore = choices.gore;
            seconds = choices.bloodSeconds;
            limit = Mathf.Clamp(choices.bloodMarks, 0, capacity);
            for (int i = limit; i < capacity; i++) marks[i].gameObject.SetActive(false);
        }

        /// <summary>A round hits a body: blood lands on the ground behind it and on a nearby wall.</summary>
        public void Splash(Vector3 point, Vector3 direction)
        {
            if (gore == Gore.Low) return;
            direction.y = 0;
            direction.Normalize();
            int drops = gore == Gore.Full ? 3 : 1;
            for (int k = 0; k < drops; k++)
            {
                var along = Quaternion.Euler(0, Random.Range(-16f, 16f) * (k + 1), 0) * direction;
                var ground = new Vector3(point.x, 0, point.z) + along * (.45f + k * .5f);
                ground.y = Mathf.Abs(point.x) > 5.4f ? .135f : 0;
                Stamp(ground, Vector3.down, Vector3.Cross(Vector3.down, along), splashWidth * Random.Range(.75f, 1.25f), Random.Range(2, 4), false);
            }
            // Only houses catch blood. Anything with a body of its own is a person, and a stamp would paint the whole face red.
            if (!Physics.Raycast(point, direction, out var wall, wallReach) || wall.rigidbody || Mathf.Abs(wall.normal.y) > .4f) return;
            Stamp(wall.point, -wall.normal, Vector3.up, splashWidth * 1.2f, 2, false);
        }

        /// <summary>A body goes down: a pool spreads beneath it.</summary>
        public void Pool(Vector3 point)
        {
            float size = poolWidth * (gore == Gore.Low ? .45f : gore == Gore.High ? 1 : 1.4f) * Random.Range(.85f, 1.15f);
            Stamp(point, Vector3.down, Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward, size, Random.Range(0, 2), true);
        }

        private void Stamp(Vector3 at, Vector3 forward, Vector3 up, float size, int tile, bool spreading)
        {
            if (limit == 0) return;
            int i = next = (next + 1) % limit;
            var decal = marks[i];
            decal.transform.SetPositionAndRotation(at - forward * Depth * .5f, Quaternion.LookRotation(forward, up));
            // The atlas holds two pools in the upper row and two splatters in the lower row.
            decal.uvScale = new Vector2(.5f, .5f);
            decal.uvBias = new Vector2(tile % 2 * .5f, tile < 2 ? .5f : 0);
            decal.fadeFactor = 1;
            born[i] = Time.time;
            width[i] = size;
            grows[i] = spreading;
            Resize(i, spreading ? .12f : 1);
            decal.gameObject.SetActive(true);
        }

        private void Resize(int i, float share)
        {
            marks[i].size = new Vector3(width[i] * share, width[i] * share, Depth);
            marks[i].pivot = new Vector3(0, 0, Depth * .5f);
        }

        private void Update()
        {
            for (int i = 0; i < limit; i++)
            {
                if (!marks[i].gameObject.activeSelf) continue;
                float age = Time.time - born[i];
                if (grows[i] && age < poolSeconds + 1) Resize(i, Mathf.Lerp(.12f, 1, 1 - Mathf.Pow(1 - Mathf.Clamp01(age / poolSeconds), 2.4f)));
                float left = seconds - age;
                if (left < 6) marks[i].fadeFactor = Mathf.Clamp01(left / 6);
                if (left <= 0) marks[i].gameObject.SetActive(false);
            }
        }
    }
}
