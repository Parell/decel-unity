using System;
using System.Collections;
using UnityEngine;

namespace Decel.Dialogue
{
    public class CommandDatabaseExtensionExample : CommandDatabaseExtension
    {
        new public static void Extend(CommandDatabase database)
        {
            // Add command with no parameters
            database.AddCommand("print", new Action(PrintDefaultMessage));
            database.AddCommand("print_1p", new Action<string>(PrintMessage));
            database.AddCommand("print_2p", new Action<string[]>(PrintLines));

            // Add lambda
            database.AddCommand("lambda", new Action(() => { Debug.Log("Printing from lambda command..."); }));
            database.AddCommand("lambda_1p", new Action<string>((arg) => { Debug.Log($"Message: {arg}"); }));
            database.AddCommand("lambda_2p", new Action<string[]>((arg) => { Debug.Log(string.Join(", ", arg)); }));

            // Add coroutine
            database.AddCommand("process", new Func<IEnumerator>(SimpleProcess));
            database.AddCommand("process_1p", new Func<string, IEnumerator>(LineProcess));
            database.AddCommand("process_mp", new Func<string[], IEnumerator>(MultiLineProcess));
        }

        private static void PrintDefaultMessage()
        {
            Debug.Log("Printing...");
        }

        private static void PrintMessage(string message)
        {
            Debug.Log($"Message: {message}");
        }

        private static void PrintLines(string[] lines)
        {
            var i = 1;
            foreach (var line in lines)
            {
                Debug.Log($"{i++}, {line}");
            }
        }

        private static IEnumerator SimpleProcess()
        {
            for (int i = 0; i < 5; i++)
            {
                Debug.Log($"Process running... [{i}]");
                yield return new WaitForSeconds(1);
            }
        }

        private static IEnumerator LineProcess(string data)
        {
            if (int.TryParse(data, out int num))
            {
                for (int i = 0; i <= num; i++)
                {
                    Debug.Log($"Process running... [{i}]");
                    yield return new WaitForSeconds(1);
                }
            }
        }

        private static IEnumerator MultiLineProcess(string[] data)
        {
            foreach (var line in data)
            {
                Debug.Log($"Process message: {line}");
                yield return new WaitForSeconds(0.5f);
            }
        }
    }
}
