using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Decel
{
    public class ButtonEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Text text;
        private string originalText;

        private void Start()
        {
            text = GetComponent<Text>();
            originalText = text.text;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            text.text = "   " + originalText + "";
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            text.text = originalText;
        }
    }
}
