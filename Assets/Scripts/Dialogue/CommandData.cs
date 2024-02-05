using System.Collections.Generic;
using System.Text;

namespace Decel.Dialogue
{
    public class CommandData
    {
        public List<Command> commands;

        private const char COMMANDSPLITTER = ',';
        private const char ARGUMENTSCONTAINER = '(';
        private const string WAITCOMMAND = "[wait]";

        public struct Command
        {
            public string name;
            public string[] arguments;
            public bool waitForCompletion;
        }

        public CommandData(string rawCommands)
        {
            commands = RipCommands(rawCommands);
        }

        private List<Command> RipCommands(string rawCommands)
        {
            string[] data = rawCommands.Split(COMMANDSPLITTER, (char)System.StringSplitOptions.RemoveEmptyEntries);
            List<Command> result = new List<Command>();

            foreach (var cmd in data)
            {
                Command command = new Command();
                int index = cmd.IndexOf(ARGUMENTSCONTAINER);
                command.name = cmd.Substring(0, index).Trim();

                if (command.name.ToLower().StartsWith(WAITCOMMAND))
                {
                    command.name = command.name.Substring(WAITCOMMAND.Length);
                    command.waitForCompletion = true;
                }
                else
                {
                    command.waitForCompletion = false;
                }

                command.arguments = GetArgs(cmd.Substring(index + 1, cmd.Length - index - 2));
                result.Add(command);
            }

            return result;
        }

        private string[] GetArgs(string args)
        {
            List<string> argList = new List<string>();
            // https://github.com/Cysharp/ZString
            StringBuilder currentArg = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == '"')
                {
                    inQuotes = !inQuotes;
                    continue;
                }

                if (!inQuotes && args[i] == ' ')
                {
                    argList.Add(currentArg.ToString());
                    currentArg.Clear();
                    continue;
                }

                currentArg.Append(args[i]);
            }

            if (currentArg.Length > 0)
            {
                argList.Add(currentArg.ToString());
            }

            return argList.ToArray();
        }
    }
}