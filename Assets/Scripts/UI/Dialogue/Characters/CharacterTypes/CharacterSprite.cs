using System.Collections;
using UnityEngine;

namespace Dialogue
{
    public class CharacterSprite : Character
    {
        private CanvasGroup canvasGroupRoot => root.GetComponent<CanvasGroup>();

        public CharacterSprite(string name, CharacterConfigData config, GameObject prefab) : base(name, config, prefab)
        {
            canvasGroupRoot.alpha = 0;

            Debug.Log($"Created sprite character {name}");
        }

        public override IEnumerator ShowingOrHiding(bool show)
        {
            float targetAlpha = show ? 1f : 0;

            CanvasGroup self = canvasGroupRoot;

            while (self.alpha != targetAlpha)
            {
                self.alpha = Mathf.MoveTowards(self.alpha, targetAlpha, 3f * Time.deltaTime);
                yield return null;
            }

            coroutineRevealing = null;
            coroutineHiding = null;
        }
    }
}