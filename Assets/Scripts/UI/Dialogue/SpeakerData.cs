using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Decel.Dialogue
{
    public class SpeakerData
    {
        public string displayName => castName != string.Empty ? castName : name;
        public string name, castName;
        public Vector2 castPosition;
        public List<(int layer, string expression)> castExpressions { get; set; }

        private const string NAMECAST = " as ";
        private const string POSITIONCAST = " at ";
        private const string EXPRESSIONCAST = " [";
        private const char AXISDELIMITER = ':';
        private const char EXPRESSIONLAYERJOINER = ',';
        private const char EXPRESSIONLAYERDELIMITER = ':';

        public SpeakerData(string rawSpeaker)
        {
            string pattern = @$"{NAMECAST}|{POSITIONCAST}|{EXPRESSIONCAST.Insert(EXPRESSIONCAST.Length - 1, @"\")}";
            MatchCollection matches = Regex.Matches(rawSpeaker, pattern);

            castName = "";
            castPosition = Vector2.zero;
            castExpressions = new List<(int layer, string expression)>();

            // If no match, then return same line
            if (matches.Count == 0)
            {
                name = rawSpeaker;
                return;
            }

            // Else isolate speaker name by finding first match
            int index = matches[0].Index;

            name = rawSpeaker.Substring(0, index);

            for (int i = 0; i < matches.Count; i++)
            {
                Match match = matches[i];

                int startIndex = 0, endIndex = 0;

                if (match.Value == NAMECAST)
                {
                    startIndex = match.Index + NAMECAST.Length;
                    endIndex = (i < matches.Count - 1) ? matches[i + 1].Index : rawSpeaker.Length;
                    castName = rawSpeaker.Substring(startIndex, endIndex - startIndex);
                }
                else if (match.Value == POSITIONCAST)
                {
                    startIndex = match.Index + POSITIONCAST.Length;
                    endIndex = (i < matches.Count - 1) ? matches[i + 1].Index : rawSpeaker.Length;
                    string castPos = rawSpeaker.Substring(startIndex, endIndex - startIndex);

                    string[] axis = castPos.Split(AXISDELIMITER, (char)System.StringSplitOptions.RemoveEmptyEntries);

                    float.TryParse(axis[0], out castPosition.x);

                    if (axis.Length > 1)
                    {
                        float.TryParse(axis[1], out castPosition.y);
                    }
                }
                else if (match.Value == EXPRESSIONCAST)
                {
                    startIndex = match.Index + EXPRESSIONCAST.Length;
                    endIndex = (i < matches.Count - 1) ? matches[i + 1].Index : rawSpeaker.Length;
                    string castExp = rawSpeaker.Substring(startIndex, endIndex - (startIndex + 1));

                    castExpressions = castExp.Split(EXPRESSIONLAYERJOINER)
                    .Select(x =>
                    {
                        var parts = x.Trim().Split(EXPRESSIONLAYERDELIMITER);
                        return (int.Parse(parts[0]), parts[1]);
                    }).ToList();
                }
            }
        }
    }
}