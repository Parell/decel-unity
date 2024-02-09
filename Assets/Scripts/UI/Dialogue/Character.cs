using UnityEngine;

namespace Decel.Dialogue
{
    public abstract class Character
    {
        public string name = "";
        public RectTransform root = null;

        public enum CharacterType
        {
            Text,
            Sprite,
            SpriteSheet,
            Live2D,
            Model3D
        }
    }
}