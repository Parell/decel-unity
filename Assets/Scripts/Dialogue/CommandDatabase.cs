using System;
using System.Collections.Generic;
using UnityEngine;

namespace Decel.Dialogue
{
    public class CommandDatabase
    {
        private Dictionary<string, Delegate> database = new Dictionary<string, Delegate>();

        public bool HasCommand(string commandName) => database.ContainsKey(commandName);

        public void AddCommand(string commandName, Delegate command)
        {
            if (!database.ContainsKey(commandName))
            {
                database.Add(commandName, command);

            }
            else
            {
                Debug.LogError($"Command already exists in database {commandName}");
            }
        }

        public Delegate GetCommand(string commandName)
        {
            if (!database.ContainsKey(commandName))
            {
                Debug.LogError($"Command {commandName} doesn't exists in database");
                return null;
            }

            return database[commandName];
        }
    }
}