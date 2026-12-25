using System.Collections.Generic;
using LazyCoder.Core;
using TMPro;
using UnityEngine;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Lays a gradient, still or moving, over the characters inside a <c>&lt;link="id"&gt;</c> of its text, for
    /// every id given a gradient through <see cref="Register"/>; the rest of the text keeps its own colours. Only
    /// vertex colours are written, so the font's outline keeps its colour. Costs nothing while the text has no registered link.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class GuiTextGradient : MonoBase
    {
        private static readonly Dictionary<string, (Gradient gradient, float cycle, GuiTextGradientMotion motion)> Gradients = new();

        [Tooltip("Only for gradients that run: how many times the gradient fits across the link's width, 1 shows each colour once.")]
        [Min(0.01f)]
        [SerializeField] private float _repeat = 1f;

        private TMP_Text _text;

        // Only a text in the world has one, a text on a canvas has a CanvasRenderer
        private Renderer _renderer;

        // TextMeshPro hands a text in the world linear vertex colours, a canvas converts them itself
        private bool _isLinear;

        // A still gradient is painted once per mesh, and the mesh may have been built while this was disabled
        private bool _isStillDirty;

        #region MonoBehaviour

        private void Awake()
        {
            Cache();
        }

        protected override void OnEnable()
        {
            base.OnEnable();

            _isStillDirty = true;

            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(TMPro_EventManager_TextChanged);
        }

        protected override void OnDisable()
        {
            base.OnDisable();

            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(TMPro_EventManager_TextChanged);
        }

        protected override void LateTick()
        {
            base.LateTick();

            if (_renderer != null && !_renderer.isVisible)
                return;

            // Unscaled, so a paused game keeps the colours running
            Apply(_isStillDirty, Time.unscaledTime);
        }

        #endregion

        #region Functions -> Private

        // A rebuilt mesh comes back in the text's own colours, painted again before it is drawn so it never blinks
        private void TMPro_EventManager_TextChanged(Object obj)
        {
            if (obj == _text)
                Apply(true, Time.unscaledTime);
        }

        private void Cache()
        {
            _text = GetComponent<TMP_Text>();
            _renderer = GetComponent<Renderer>();
            _isLinear = _text is TextMeshPro && QualitySettings.activeColorSpace == ColorSpace.Linear;
        }

        private void Apply(bool isStillPainted, float time)
        {
            TMP_TextInfo info = _text.textInfo;

            if (info == null || info.linkCount == 0)
                return;

            _isStillDirty &= !isStillPainted;

            bool isChanged = false;

            for (int i = 0; i < info.linkCount; i++)
            {
                TMP_LinkInfo link = info.linkInfo[i];

                if (!Gradients.TryGetValue(link.GetLinkID(), out (Gradient gradient, float cycle, GuiTextGradientMotion motion) entry))
                    continue;

                if (entry.motion == GuiTextGradientMotion.Still && !isStillPainted)
                    continue;

                isChanged |= ApplyLink(info, link, entry.gradient, time / entry.cycle, entry.motion);
            }

            if (isChanged)
                _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }

        private bool ApplyLink(TMP_TextInfo info, TMP_LinkInfo link, Gradient gradient, float offset, GuiTextGradientMotion motion)
        {
            int first = link.linkTextfirstCharacterIndex;
            int end = Mathf.Min(first + link.linkTextLength, info.characterCount);

            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;

            for (int c = first; c < end; c++)
            {
                TMP_CharacterInfo character = info.characterInfo[c];

                if (!character.isVisible)
                    continue;

                min = Vector2.Min(min, character.bottomLeft);
                max = Vector2.Max(max, character.topRight);
            }

            if (min.x > max.x)
                return false;

            float width = Mathf.Max(0.0001f, max.x - min.x);
            float height = Mathf.Max(0.0001f, max.y - min.y);

            float angle = Mathf.Repeat(offset, 1f) * Mathf.PI * 2f;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));

            for (int c = first; c < end; c++)
            {
                TMP_CharacterInfo character = info.characterInfo[c];

                if (!character.isVisible)
                    continue;

                TMP_MeshInfo mesh = info.meshInfo[character.materialReferenceIndex];
                int vertex = character.vertexIndex;

                for (int v = vertex; v < vertex + 4; v++)
                {
                    // Per vertex, not per character, so the colours flow across each glyph rather than step
                    float x = (mesh.vertices[v].x - min.x) / width;
                    float y = (mesh.vertices[v].y - min.y) / height;

                    // Spinning, the middle of the gradient always goes through the middle of the text. Measured on
                    // its box rather than in units, so a wide word still shows both ends when they are up and down.
                    float t = motion switch
                    {
                        GuiTextGradientMotion.Spin => Mathf.Clamp01(0.5f + (x - 0.5f) * direction.x + (y - 0.5f) * direction.y),
                        GuiTextGradientMotion.Run => Mathf.Repeat(x * _repeat - offset, 1f),
                        _ => x,
                    };

                    Color evaluated = gradient.Evaluate(t);
                    Color32 color = _isLinear ? evaluated.linear : evaluated;

                    color.a = mesh.colors32[v].a;
                    mesh.colors32[v] = color;
                }
            }

            return true;
        }

        #endregion

        #region Functions -> Public

        /// <summary>
        /// Gives <c>&lt;link="<paramref name="linkId"/>"&gt;</c> the gradient in every <see cref="GuiTextGradient"/>
        /// text, moved through once every <paramref name="cycle"/> seconds unless it is still.
        /// Ids are shared by the whole game: registering one again replaces its gradient, so prefix them by system.
        /// </summary>
        public static void Register(string linkId, Gradient gradient, float cycle, GuiTextGradientMotion motion = GuiTextGradientMotion.Run)
        {
            Gradients[linkId] = (gradient, Mathf.Max(0.01f, cycle), motion);
        }

        /// <summary>
        /// Paints the text as it looks <paramref name="time"/> seconds in. For editor previews, where nothing ticks;
        /// in the game the text paints itself.
        /// </summary>
        public void Paint(float time)
        {
            if (_text == null)
                Cache();

            Apply(true, time);
        }

        #endregion
    }

    // Serialized as an int: append, never reorder
    public enum GuiTextGradientMotion
    {
        [InspectorName("Still (left to right)")]
        Still,

        [InspectorName("Run (left to right, loops: last key same as the first)")]
        Run,

        [InspectorName("Spin (turns around the middle)")]
        Spin,
    }
}
