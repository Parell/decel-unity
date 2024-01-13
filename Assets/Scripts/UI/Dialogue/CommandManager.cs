using UnityEngine;
using System.Reflection;
using System.Linq;
using System;
using System.Collections;

namespace Decel.Dialogue
{
    public class CommandManager : MonoBehaviour
    {
        public static CommandManager Instance { get; private set; }
        private static Coroutine process = null;
        public static bool isRunningProcess => process != null;

        private CommandDatabase database;

        private void Awake()
        {
            Instance = this;

            database = new CommandDatabase();

            Assembly assembly = Assembly.GetExecutingAssembly();
            Type[] extensionTypes = assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(CommandDatabaseExtension))).ToArray();

            foreach (var extension in extensionTypes)
            {
                MethodInfo extendMethod = extension.GetMethod("Extend");
                extendMethod.Invoke(null, new object[] { database });
            }
        }

        public Coroutine Execute(string commandName, params string[] arguments)
        {
            Delegate command = database.GetCommand(commandName);

            if (command == null) { return null; }

            return StartProcess(commandName, command, arguments);
        }

        private Coroutine StartProcess(string commandName, Delegate command, string[] arguments)
        {
            StopCurrentProcess();

            process = StartCoroutine(RunningProcess(command, arguments));

            return process;
        }

        private void StopCurrentProcess()
        {
            if (process != null)
            {
                StopCoroutine(process);
            }

            process = null;
        }

        private IEnumerator RunningProcess(Delegate command, string[] args)
        {
            yield return WaitingForProcessToComplete(command, args);

            process = null;
        }

        private IEnumerator WaitingForProcessToComplete(Delegate command, string[] args)
        {
            if (command is Action)
            {
                command.DynamicInvoke();
            }
            else if (command is Action<string>)
            {
                command.DynamicInvoke(args[0]);
            }
            else if (command is Action<string[]>)
            {
                command.DynamicInvoke((object)args);
            }
            else if (command is Func<IEnumerator>)
            {
                yield return ((Func<IEnumerator>)command)();
            }
            else if (command is Func<string, IEnumerator>)
            {
                yield return ((Func<string, IEnumerator>)command)(args[0]);
            }
            else if (command is Func<string[], IEnumerator>)
            {
                yield return ((Func<string[], IEnumerator>)command)(args);
            }
        }
    }
}