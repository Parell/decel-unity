using UnityEngine;
using UnityEngine.UI;

namespace Decel.UI
{
    public class CustomTextField : MonoBehaviour
    {
        [SerializeField] private Text labelText;
        [SerializeField] private Text valueText;
        [SerializeField] private Text unitText;
        public string labelString;
        [SerializeField] private string initValueString;
        [SerializeField] private string initUnitString;

        private void OnValidate()
        {
            if (Application.isPlaying == false && labelText != null)
            {
                SetLabelText(labelString);
                SetValueText(initValueString);
                SetUnitText(initUnitString);
            }
        }

        private void Start()
        {
            SetLabelText(labelString);
            SetValueText(initValueString);
            SetUnitText(initUnitString);
        }

        public void SetLabelText(string text)
        {
            labelText.text = text;
        }

        public void SetValueText(string text)
        {
            valueText.text = text;
        }

        public void SetUnitText(string text)
        {
            unitText.text = text;
        }
    }
}