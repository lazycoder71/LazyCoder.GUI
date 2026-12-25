using LazyCoder.Inspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LazyCoder.Gui
{
    /// <summary>
    /// Multiplies a graphic by a colour per corner, so one white sprite (sliced included) serves every colour. The
    /// sprite's black outline stays black.
    /// </summary>
    public class GuiCornerGradient : BaseMeshEffect
    {
        [Title("Config")]
        [Tooltip("A sliced sprite's middle is only two triangles: corners where top left + bottom right is about the same as top right + bottom left blend with no crease along the diagonal.")]
        [SerializeField] private VertexGradient _colors = new(Color.white);

        public VertexGradient Colors
        {
            get => _colors;
            set
            {
                if (_colors.topLeft == value.topLeft && _colors.topRight == value.topRight &&
                    _colors.bottomLeft == value.bottomLeft && _colors.bottomRight == value.bottomRight)
                    return;

                _colors = value;

                if (graphic != null)
                    graphic.SetVerticesDirty();
            }
        }

        #region Functions -> Public

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive())
                return;

            Rect rect = graphic.GetPixelAdjustedRect();
            UIVertex vertex = default;

            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);

                float x = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
                float y = Mathf.InverseLerp(rect.yMin, rect.yMax, vertex.position.y);

                Color color = Color.Lerp(
                    Color.Lerp(_colors.bottomLeft, _colors.bottomRight, x),
                    Color.Lerp(_colors.topLeft, _colors.topRight, x), y);

                vertex.color = vertex.color * color;
                vh.SetUIVertex(vertex, i);
            }
        }

        #endregion
    }
}
