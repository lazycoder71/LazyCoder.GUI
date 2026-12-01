using LazyCoder.Audio;
using LazyCoder.SO;
using Alchemy.Inspector;
using UnityEngine;

namespace LazyCoder.Gui
{
    public class GuiSos : ScriptableObjectSingleton<GuiSos>
    {
        [Title("Button Lazy")]
        [SerializeField] private AudioConfig _btnLazySfxClickDefault;

        public static AudioConfig BtnLazySfxClickDefault => Instance._btnLazySfxClickDefault;
    }
}