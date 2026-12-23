using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>A thin frame of light round a whole building: four edges on the ground, four on the roof and a short post at every corner.</summary>
    public sealed class AddressFrame : MonoBehaviour
    {
        [SerializeField, Tooltip("Twelve bars, each one metre long along its own Z. Four on the ground, four on the roof, four corner posts.")] private Transform[] bars = { };
        [SerializeField, Tooltip("Colour of the light.")] private Color light = new(1, .74f, .30f);
        [SerializeField, Tooltip("Strength of the light. It follows the exposure of the evening."), Min(0)] private float strength = .35f;
        [SerializeField, Tooltip("Thickness of a bar in metres, per metre of camera distance."), Range(0, .02f)] private float thickness = .0028f;
        [SerializeField, Tooltip("Height of the corner posts in metres. Taller ones would cross the picture."), Min(0)] private float post = 1.6f;
        [SerializeField, Tooltip("Metres between the wall and the frame."), Min(0)] private float gap = .12f;

        private static readonly int emissive = Shader.PropertyToID("_EmissiveColor");
        private MaterialPropertyBlock block;
        private Renderer[] looks;

        /// <summary>Connect the bars from the authoring tool.</summary>
        public void Wire(Transform[] edges, Color tint, float power)
        {
            bars = edges; light = tint; strength = power;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            looks = new Renderer[bars.Length];
            for (int i = 0; i < bars.Length; i++) looks[i] = bars[i].GetComponent<Renderer>();
        }

        /// <summary>Put the frame round a building.</summary>
        internal void Show(Bounds walls, Vector3 eye, float lampPower)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            var low = walls.min - new Vector3(gap, -.2f, gap);
            var high = walls.max + new Vector3(gap, .1f, gap);
            for (int level = 0; level < 2; level++)
            {
                float y = level == 0 ? low.y : high.y;
                Bar(level * 4, new Vector3(low.x, y, low.z), new Vector3(high.x, y, low.z), eye);
                Bar(level * 4 + 1, new Vector3(high.x, y, low.z), new Vector3(high.x, y, high.z), eye);
                Bar(level * 4 + 2, new Vector3(high.x, y, high.z), new Vector3(low.x, y, high.z), eye);
                Bar(level * 4 + 3, new Vector3(low.x, y, high.z), new Vector3(low.x, y, low.z), eye);
            }
            for (int c = 0; c < 4; c++)
            {
                float x = c is 0 or 3 ? low.x : high.x, z = c < 2 ? low.z : high.z;
                Bar(8 + c, new Vector3(x, low.y, z), new Vector3(x, low.y + post, z), eye);
            }
            block.SetColor(emissive, light * (lampPower * strength));
            foreach (var look in looks) look.SetPropertyBlock(block);
        }

        internal void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        // Every bar is as wide as its nearest point asks for, so it stays a thin line on the screen.
        private void Bar(int i, Vector3 from, Vector3 to, Vector3 eye)
        {
            var axis = to - from;
            var nearest = from + axis * Mathf.Clamp01(Vector3.Dot(eye - from, axis) / axis.sqrMagnitude);
            float width = Mathf.Clamp(Vector3.Distance(eye, nearest) * thickness, .012f, .25f);
            bars[i].SetPositionAndRotation((from + to) * .5f, Quaternion.LookRotation(axis));
            bars[i].localScale = new Vector3(width, width, axis.magnitude + width);
        }
    }
}
