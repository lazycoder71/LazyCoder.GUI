using LazyCoder.Audio;
using LazyCoder.SO;
using LazyCoder.Inspector;
using UnityEngine;

namespace LazyCoder.Gui
{
    public class GuiSos : ScriptableObjectSingleton<GuiSos>
    {
        [Title("Button Lazy")]
        [SerializeField] private AudioConfig _btnLazySfxClickDefault;

        [Title("Object 3D")]
        [Tooltip("Where GuiObject3D stages start. Keep it beyond every game camera's far plane")]
        [SerializeField] private Vector3 _object3DStageOrigin = new Vector3(0f, -10000f, 0f);

        [Tooltip("Distance between two GuiObject3D stages, larger than any model they show")]
        [Min(1f)]
        [SerializeField] private float _object3DStageSpacing = 100f;

        public static AudioConfig BtnLazySfxClickDefault => Instance._btnLazySfxClickDefault;

        public static Vector3 Object3DStageOrigin => Instance._object3DStageOrigin;

        public static float Object3DStageSpacing => Instance._object3DStageSpacing;
    }
}