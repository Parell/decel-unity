using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Decel.Dialogue
{
    public class DialogueData
    {
        private const string segmentIdentifierPattern = @"\{[ca]\}|\{w[ca]\s\d*\.?\d*\}";
        public List<DialogueSegment> segments;

        public bool hasDialogue => segments.Count > 0;

        public DialogueData(string rawDialogue)
        {
            segments = RipSegments(rawDialogue);
        }

        private List<DialogueSegment> RipSegments(string rawDialogue)
        {
            List<DialogueSegment> segments = new List<DialogueSegment>();
            MatchCollection matches = Regex.Matches(rawDialogue, segmentIdentifierPattern);

            int lastIndex = 0;

            DialogueSegment segment = new DialogueSegment
            {
                dialogue = matches.Count == 0 ? rawDialogue : rawDialogue.Substring(0, matches[0].Index),
                startSignal = DialogueSegment.StartSignal.NONE,
                signalDelay = 0
            };
            segments.Add(segment);

            if (matches.Count == 0)
            {
                return segments;
            }
            else
            {
                lastIndex = matches[0].Index;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];
                segment = new DialogueSegment();

                //Get start signal for segment
                string signalMatch = match.Value; //{A}
                signalMatch = signalMatch.Substring(1, match.Length - 2);
                string[] signalSplit = signalMatch.Split(' ');

                segment.startSignal = (DialogueSegment.StartSignal)Enum.Parse(typeof(DialogueSegment.StartSignal), signalSplit[0].ToUpper());

                //Get the signal delay
                if (signalSplit.Length > 1)
                {
                    float.TryParse(signalSplit[1], out segment.signalDelay);
                }

                //Get the dialogue segement start and end
                int nextIndex = i + 1 < matches.Count ? matches[i + 1].Index : rawDialogue.Length;
                segment.dialogue = rawDialogue.Substring(lastIndex + match.Length, nextIndex - (lastIndex + match.Length));
                lastIndex = nextIndex;

                segments.Add(segment);
            }

            return segments;
        }

        public struct DialogueSegment
        {
            public string dialogue;
            public enum StartSignal { NONE, C, A, WC, WA }
            public StartSignal startSignal;
            public float signalDelay;
            public bool append => startSignal == StartSignal.A || startSignal == StartSignal.WA;
        }
    }
}