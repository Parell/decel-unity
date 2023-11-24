using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class TimePrompt : MonoBehaviour
    {
        public static TimePrompt Instance;
        public GameObject timeSkipPrompt;
        public Button acceptButton;
        public Button cancelButton;
        public Text text;
        private bool userResponseReceived = false;

        private void Start()
        {
            Instance = this;
            timeSkipPrompt.SetActive(false);
            acceptButton.onClick.AddListener(OnAcceptButtonClicked);
            cancelButton.onClick.AddListener(OnCancelButtonClicked);
        }

        private IEnumerator WaitForUserResponse(double timeToSkipTo)
        {
            timeSkipPrompt.SetActive(true);
            userResponseReceived = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            //text.text = "PLAYER \n WANTS TO <b>SKIP TIME</b> TO\n" + (timeToSkipTo - PhysicsManager.instance.time) + "s";

            while (userResponseReceived == false)
            {
                yield return null;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            timeSkipPrompt.SetActive(false);
        }

        public void OnAcceptButtonClicked()
        {
            userResponseReceived = true;
            PhysicsManager.Instance.CmdSendTimeSkipResponse(userResponseReceived);
        }

        public void OnCancelButtonClicked()
        {
            userResponseReceived = false;
            PhysicsManager.Instance.CmdSendTimeSkipResponse(userResponseReceived);
        }

        public void RequestTimeSkipPrompt(double timeToSkipTo)
        {
            StartCoroutine(WaitForUserResponse(timeToSkipTo));
        }
    }
}
