using System.Collections.Generic;
using UnityEngine;

public class IndicatorObjectPool : MonoBehaviour
{
    public static IndicatorObjectPool instance;
    public Indicator boxPooledObject;
    public Indicator arrowPooledObject;
    public int pooledAmount = 1;
    public bool willGrow = true;
    private List<Indicator> boxPooledObjects;
    private List<Indicator> arrowPooledObjects;

    private void Start()
    {
        instance = this;
        boxPooledObjects = new List<Indicator>();
        arrowPooledObjects = new List<Indicator>();

        for (int i = 0; i < pooledAmount; i++)
        {
            Indicator box = Instantiate(boxPooledObject);
            box.transform.SetParent(transform, false);
            box.Activate(false);
            boxPooledObjects.Add(box);
        }

        for (int i = 0; i < pooledAmount; i++)
        {
            Indicator arrow = Instantiate(arrowPooledObject);
            arrow.transform.SetParent(transform, false);
            arrow.Activate(false);
            arrowPooledObjects.Add(arrow);
        }
    }

    public Indicator GetPooledObject(IndicatorType indicatorType)
    {
        if (indicatorType == IndicatorType.Box)
        {
            for (int i = 0; i < boxPooledObjects.Count; i++)
            {
                if (!boxPooledObjects[i].Active)
                {
                    return boxPooledObjects[i];
                }
            }
            if (willGrow)
            {
                Indicator box = Instantiate(boxPooledObject);
                box.transform.SetParent(transform, false);
                box.Activate(false);
                boxPooledObjects.Add(box);
                return box;
            }
            return null;
        }
        else
        {
            for (int i = 0; i < arrowPooledObjects.Count; i++)
            {
                if (!arrowPooledObjects[i].Active)
                {
                    return arrowPooledObjects[i];
                }
            }
            if (willGrow)
            {
                Indicator arrow = Instantiate(arrowPooledObject);
                arrow.transform.SetParent(transform, false);
                arrow.Activate(false);
                arrowPooledObjects.Add(arrow);
                return arrow;
            }
            return null;
        }
    }

    public void DeactivateAllPooledObjects(IndicatorType indicatorType)
    {
        if (indicatorType == IndicatorType.Box)
        {
            foreach (Indicator box in boxPooledObjects)
            {
                box.Activate(false);
            }
        }
        else
        {
            foreach (Indicator arrow in arrowPooledObjects)
            {
                arrow.Activate(false);
            }
        }
    }
}
