using UnityEngine;
using UnityEngine.UI;

public class Indicator : MonoBehaviour
{
    [SerializeField] private IndicatorType indicatorType;
    private Image indicatorImage;
    private Text distanceText;

    public bool Active
    {
        get { return transform.gameObject.activeInHierarchy; }
    }

    public IndicatorType Type
    {
        get { return indicatorType; }
    }

    void Awake()
    {
        indicatorImage = transform.GetComponent<Image>();
        distanceText = transform.GetComponentInChildren<Text>();
    }

    public void SetImageColor(Color color)
    {
        indicatorImage.color = color;
    }

    public void SetTextDistance(float value)
    {
        var m = value;
        var km = value / 1000;
        string newString;

        if (value >= 1000)
        {
            newString = km.ToString("#,##0.0") + " km";
        }
        else
        {
            newString = m.ToString("#,##0.0") + " m";
        }

        if (value == 0)
        {
            newString = "";
        }

        distanceText.text = newString;
    }

    public void SetTextRotation(Quaternion rotation)
    {
        distanceText.rectTransform.rotation = rotation;
    }

    public void Activate(bool value)
    {
        transform.gameObject.SetActive(value);
    }
}

public enum IndicatorType
{
    Box,
    Arrow
}
