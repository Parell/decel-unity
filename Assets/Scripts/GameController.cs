using UnityEngine;

public class GameController : MonoBehaviour
{
    public static GameController Instance;
    [SerializeField] private int targetFrameRate = 50;
    private int lastTargetFrameRate;

    private void Update()
    {
        if (lastTargetFrameRate != targetFrameRate)
        {
            Application.targetFrameRate = targetFrameRate;

            lastTargetFrameRate = targetFrameRate;
        }
    }
}
