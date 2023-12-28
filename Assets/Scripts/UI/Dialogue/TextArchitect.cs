using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Decel.Dialogue
{
    public class TextArchitect
    {
        private Text text;
        private Text worldText;
        public Text Text => text != null ? text : worldText;

        public string currentText => Text.text;
        public string targetText { get; private set; } = "";
        public string preText { get; private set; } = "";
        //private int preTextLength = 0;

        public string fullTargetText => preText + targetText;

        public enum BuildMethod { Instant, Typewriter, Fade }
        public BuildMethod buildMethod = BuildMethod.Instant;

        public Color textColor { get { return Text.color; } set { Text.color = value; } }

        public float speed { get { return baseSpeed * speedMultiplier; } set { speedMultiplier = value; } }
        private const float baseSpeed = 1;
        private float speedMultiplier = 1;

        public int charactersPerCycle { get { return speed <= 2f ? characterMultiplier : speed <= 2.5f ? characterMultiplier * 2 : characterMultiplier * 3; } }
        private int characterMultiplier = 1;

        public bool hurryUp = false;

        public TextArchitect(Text text)
        {
            this.text = text;
        }

        public Coroutine Append(string text)
        {
            preText = Text.text;
            targetText = text;

            Stop();

            buildProcess = Text.StartCoroutine(Building());
            return buildProcess;
        }

        public Coroutine Build(string text)
        {
            preText = "";
            targetText = text;

            Stop();

            buildProcess = Text.StartCoroutine(Building());
            return buildProcess;
        }

        private Coroutine buildProcess = null;
        public bool isBuilding => buildProcess != null;

        public void Stop()
        {
            if (!isBuilding)
            {
                return;
            }

            Text.StopCoroutine(buildProcess);
            buildProcess = null;
        }

        private IEnumerator Building()
        {
            Prepare();

            switch (buildMethod)
            {
                case BuildMethod.Typewriter:
                    yield return BuildTypewriter();
                    break;
                case BuildMethod.Fade:
                    yield return BuildFade();
                    break;
            }
        }

        private void OnComplete()
        {
            buildProcess = null;
            hurryUp = false;
        }

        private void Prepare()
        {
            switch (buildMethod)
            {
                case BuildMethod.Instant:
                    PrepareInstant();
                    break;
                case BuildMethod.Typewriter:
                    PrepareTypewriter();
                    break;
                case BuildMethod.Fade:
                    PrepareFade();
                    break;
            }
        }

        private void PrepareInstant()
        {
            //Text.color = Text.color; //if TMP resets vertex colors
            Text.text = fullTargetText;
            //Text.ForceMeshUpdate();
            //Text.maxVisableCharacters = Text.textInfo.characterCount;
        }

        private void PrepareTypewriter()
        {
            // Make a type writer that goes by word and works with rich text
            // https://www.youtube.com/watch?v=Tg9S6NyD750&list=PLGSox0FgA5B58Ki4t4VqAPDycEpmkBd0i&index=3
            // https://discussions.unity.com/t/text-typewriter-without-displaying-richtext-tag/235485
            // string GetPartialPayload( string s, int typedSoFar)
            // {
            //     var tempStr = new System.Text.StringBuilder(s.Length);
            //     int count = 0;
            //     bool payload = true;
            //     for (int i = 0; i < s.Length; i++)
            //     {
            //         char c = s*;*

            // if (c == ‘<’)
            // payload = false;

            // if (payload && count < typedSoFar)
            // {
            // count++;
            // tempStr.Append(c);
            // }
            // else if (!payload)
            // tempStr.Append(c);

            // if (c == ‘>’)
            // payload = true;
            // }
            // return tempStr.ToString();
            // }
        }

        public void ForceComplete()
        {
            switch (buildMethod)
            {
                case BuildMethod.Typewriter:
                    //
                    break;
                case BuildMethod.Fade:
                    //
                    break;
            }

            Stop();
            OnComplete();
        }

        private void PrepareFade()
        {

        }

        private IEnumerator BuildTypewriter()
        {
            yield return null;
        }

        private IEnumerator BuildFade()
        {
            yield return null;
        }
    }
}
