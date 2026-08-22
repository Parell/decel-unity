using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

[InitializeOnLoad]
public static class CodexUnityBridge2020
{
    const double PollSeconds = 0.20;
    const double HeartbeatSeconds = 1.0;

    static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    static readonly string Dir = Path.Combine(Root, ".codex-unity");
    static readonly string CommandFile = Path.Combine(Dir, "command.json");
    static readonly string ResultFile = Path.Combine(Dir, "result.json");
    static readonly string PendingFile = Path.Combine(Dir, "pending.json");
    static readonly string StateFile = Path.Combine(Dir, "state.json");
    static readonly string CompileFile = Path.Combine(Dir, "compile.json");
    static readonly string ConsoleFile = Path.Combine(Dir, "console.ndjson");
    static readonly string ErrorFile = Path.Combine(Dir, "errors.log");

    static FileSystemWatcher assetsWatcher;
    static FileSystemWatcher packagesWatcher;
    static FileSystemWatcher settingsWatcher;

    static volatile bool dirty;
    static long lastDirtyTicks;
    static double nextPoll;
    static double nextHeartbeat;
    static string lastCommandId = "";
    static CompileReport activeCompile;

    static readonly object logLock = new object();
    static readonly Queue<LogEntry> logQueue = new Queue<LogEntry>();

    static CodexUnityBridge2020()
    {
        Directory.CreateDirectory(Dir);

        EditorApplication.update -= Update;
        EditorApplication.update += Update;

        EditorApplication.playModeStateChanged -= PlayModeChanged;
        EditorApplication.playModeStateChanged += PlayModeChanged;

        Application.logMessageReceivedThreaded -= LogReceived;
        Application.logMessageReceivedThreaded += LogReceived;

        CompilationPipeline.compilationStarted -= CompilationStarted;
        CompilationPipeline.compilationStarted += CompilationStarted;

        CompilationPipeline.assemblyCompilationFinished -= AssemblyFinished;
        CompilationPipeline.assemblyCompilationFinished += AssemblyFinished;

        CompilationPipeline.compilationFinished -= CompilationFinished;
        CompilationPipeline.compilationFinished += CompilationFinished;

        StartWatchers();

        BridgeResult previous = ReadJson<BridgeResult>(ResultFile);
        if (previous != null)
            lastCommandId = previous.id ?? "";

        WriteState();
    }

    static void StartWatchers()
    {
        assetsWatcher = MakeWatcher(Path.Combine(Root, "Assets"));
        packagesWatcher = MakeWatcher(Path.Combine(Root, "Packages"));
        settingsWatcher = MakeWatcher(Path.Combine(Root, "ProjectSettings"));
    }

    static FileSystemWatcher MakeWatcher(string path)
    {
        if (!Directory.Exists(path))
            return null;

        FileSystemWatcher w = new FileSystemWatcher(path);
        w.IncludeSubdirectories = true;
        w.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                         NotifyFilters.LastWrite | NotifyFilters.Size;
        w.Changed += FileChanged;
        w.Created += FileChanged;
        w.Deleted += FileChanged;
        w.Renamed += FileRenamed;
        w.EnableRaisingEvents = true;
        return w;
    }

    static void FileChanged(object sender, FileSystemEventArgs e)
    {
        if (Ignore(e.FullPath))
            return;

        dirty = true;
        lastDirtyTicks = DateTime.UtcNow.Ticks;
    }

    static void FileRenamed(object sender, RenamedEventArgs e)
    {
        if (Ignore(e.FullPath))
            return;

        dirty = true;
        lastDirtyTicks = DateTime.UtcNow.Ticks;
    }

    static bool Ignore(string path)
    {
        if (String.IsNullOrEmpty(path))
            return true;

        string p = path.Replace('\\', '/');
        return p.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
               p.EndsWith(".swp", StringComparison.OrdinalIgnoreCase) ||
               p.EndsWith("~", StringComparison.OrdinalIgnoreCase);
    }

    static void Update()
    {
        FlushLogs();

        double now = EditorApplication.timeSinceStartup;

        if (now >= nextPoll)
        {
            nextPoll = now + PollSeconds;
            ProcessCommand();
            ProcessExternalChanges();
        }

        if (now >= nextHeartbeat)
        {
            nextHeartbeat = now + HeartbeatSeconds;
            WriteState();
        }
    }

    static void ProcessExternalChanges()
    {
        if (!dirty || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        double age = (DateTime.UtcNow.Ticks - lastDirtyTicks) /
                     (double)TimeSpan.TicksPerSecond;

        if (age < 0.5)
            return;

        dirty = false;

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

        // Unity 2020.3 API: no RequestScriptCompilationOptions required.
        CompilationPipeline.RequestScriptCompilation();
    }

    static void ProcessCommand()
    {
        if (!File.Exists(CommandFile))
            return;

        BridgeCommand cmd = ReadJson<BridgeCommand>(CommandFile);

        if (cmd == null || String.IsNullOrEmpty(cmd.id) || cmd.id == lastCommandId)
            return;

        lastCommandId = cmd.id;
        string action = (cmd.action ?? "").Trim().ToLowerInvariant();

        try
        {
            if (action == "ping")
            {
                WriteResult(cmd.id, action, "done", true, "Unity 2020.3 bridge is responsive.");
                return;
            }

            if (action == "refresh")
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                WriteResult(cmd.id, action, "done", true, "AssetDatabase refreshed.");
                return;
            }

            if (action == "sync" || action == "force_compile")
            {
                RequestCompile(cmd.id, action);
                return;
            }

            if (action == "clear_logs")
            {
                File.WriteAllText(ConsoleFile, "");
                File.WriteAllText(ErrorFile, "");
                WriteResult(cmd.id, action, "done", true, "Logs cleared.");
                return;
            }

            if (action == "play")
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

                if (EditorApplication.isCompiling)
                {
                    WriteResult(cmd.id, action, "error", false, "Unity is compiling.");
                    return;
                }

                EditorApplication.isPlaying = true;
                WriteResult(cmd.id, action, "done", true, "Play Mode requested.");
                return;
            }

            if (action == "stop")
            {
                EditorApplication.isPlaying = false;
                WriteResult(cmd.id, action, "done", true, "Play Mode stopped.");
                return;
            }

            WriteResult(cmd.id, action, "error", false, "Unknown command: " + action);
        }
        catch (Exception ex)
        {
            WriteResult(cmd.id, action, "error", false, ex.ToString());
        }
    }

    static void RequestCompile(string id, string action)
    {
        CompileReport old = ReadJson<CompileReport>(CompileFile);

        PendingRequest pending = new PendingRequest();
        pending.id = id;
        pending.action = action;
        pending.baselineGeneration = old != null ? old.generation : 0;
        pending.requestedUtc = DateTime.UtcNow.ToString("O");

        WriteJson(PendingFile, pending);
        WriteResult(id, action, "working", true, "Refreshing and compiling.");

        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        CompilationPipeline.RequestScriptCompilation();
    }

    static void CompilationStarted(object context)
    {
        CompileReport old = ReadJson<CompileReport>(CompileFile);

        activeCompile = new CompileReport();
        activeCompile.generation = old != null ? old.generation + 1 : 1;
        activeCompile.status = "compiling";
        activeCompile.startedUtc = DateTime.UtcNow.ToString("O");
        activeCompile.messages = new List<CompileMessage>();

        WriteJson(CompileFile, activeCompile);
        WriteState();
    }

    static void AssemblyFinished(string assemblyPath, CompilerMessage[] messages)
    {
        if (activeCompile == null)
        {
            activeCompile = new CompileReport();
            activeCompile.generation = 1;
            activeCompile.status = "compiling";
            activeCompile.startedUtc = DateTime.UtcNow.ToString("O");
            activeCompile.messages = new List<CompileMessage>();
        }

        if (activeCompile.messages == null)
            activeCompile.messages = new List<CompileMessage>();

        for (int i = 0; i < messages.Length; i++)
        {
            CompilerMessage m = messages[i];

            CompileMessage item = new CompileMessage();
            item.file = ProjectRelative(m.file);
            item.line = m.line;
            item.column = m.column;
            item.type = m.type.ToString();
            item.message = m.message;

            activeCompile.messages.Add(item);

            if (m.type == CompilerMessageType.Error)
                activeCompile.errors++;
            else if (m.type == CompilerMessageType.Warning)
                activeCompile.warnings++;
        }

        WriteJson(CompileFile, activeCompile);
    }

    static void CompilationFinished(object context)
    {
        if (activeCompile == null)
        {
            activeCompile = ReadJson<CompileReport>(CompileFile) ?? new CompileReport();
            if (activeCompile.messages == null)
                activeCompile.messages = new List<CompileMessage>();
        }

        activeCompile.status = "finished";
        activeCompile.finishedUtc = DateTime.UtcNow.ToString("O");
        activeCompile.success = activeCompile.errors == 0;

        WriteJson(CompileFile, activeCompile);
        AppendCompileErrors(activeCompile);

        PendingRequest pending = ReadJson<PendingRequest>(PendingFile);

        if (pending != null)
        {
            string msg = activeCompile.success
                ? "Compilation succeeded."
                : "Compilation failed with " + activeCompile.errors + " error(s).";

            WriteResult(pending.id, pending.action, "done", activeCompile.success, msg);

            try { File.Delete(PendingFile); } catch { }
        }

        activeCompile = null;
        WriteState();
    }

    static void AppendCompileErrors(CompileReport report)
    {
        if (report.messages == null)
            return;

        using (StreamWriter w = new StreamWriter(ErrorFile, true))
        {
            w.WriteLine("--- Compile #" + report.generation + " " +
                        DateTime.UtcNow.ToString("O") + " ---");

            for (int i = 0; i < report.messages.Count; i++)
            {
                CompileMessage m = report.messages[i];

                if (m.type == "Error")
                    w.WriteLine(m.file + "(" + m.line + "," + m.column + "): " + m.message);
            }
        }
    }

    static void LogReceived(string condition, string stackTrace, LogType type)
    {
        LogEntry e = new LogEntry();
        e.timestampUtc = DateTime.UtcNow.ToString("O");
        e.type = type.ToString();
        e.message = condition ?? "";
        e.stackTrace = stackTrace ?? "";

        lock (logLock)
            logQueue.Enqueue(e);
    }

    static void FlushLogs()
    {
        List<LogEntry> batch = new List<LogEntry>();

        lock (logLock)
        {
            while (logQueue.Count > 0)
                batch.Add(logQueue.Dequeue());
        }

        if (batch.Count == 0)
            return;

        using (StreamWriter w = new StreamWriter(ConsoleFile, true))
        {
            for (int i = 0; i < batch.Count; i++)
            {
                LogEntry e = batch[i];
                w.WriteLine(JsonUtility.ToJson(e));

                if (e.type == "Error" || e.type == "Exception" || e.type == "Assert")
                {
                    File.AppendAllText(
                        ErrorFile,
                        "[" + e.timestampUtc + "] [" + e.type + "] " +
                        e.message + Environment.NewLine +
                        e.stackTrace + Environment.NewLine);
                }
            }
        }
    }

    static void PlayModeChanged(PlayModeStateChange state)
    {
        WriteState();
    }

    static void WriteState()
    {
        CompileReport report = ReadJson<CompileReport>(CompileFile);

        BridgeState s = new BridgeState();
        s.bridge = "ready";
        s.compatibility = "Unity 2020.3 LTS";
        s.heartbeatUtc = DateTime.UtcNow.ToString("O");
        s.unityVersion = Application.unityVersion;
        s.isCompiling = EditorApplication.isCompiling;
        s.isUpdating = EditorApplication.isUpdating;
        s.isPlaying = EditorApplication.isPlaying;
        s.lastCommandId = lastCommandId;
        s.compileGeneration = report != null ? report.generation : 0;
        s.compileStatus = report != null ? report.status : "none";
        s.compileSuccess = report != null && report.status == "finished" && report.success;
        s.compileErrors = report != null ? report.errors : 0;
        s.compileWarnings = report != null ? report.warnings : 0;

        WriteJson(StateFile, s);
    }

    static void WriteResult(string id, string action, string status, bool success, string message)
    {
        BridgeResult r = new BridgeResult();
        r.id = id;
        r.action = action;
        r.status = status;
        r.success = success;
        r.message = message;
        r.timestampUtc = DateTime.UtcNow.ToString("O");

        WriteJson(ResultFile, r);
    }

    static T ReadJson<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path))
                return null;

            return JsonUtility.FromJson<T>(File.ReadAllText(path));
        }
        catch
        {
            return null;
        }
    }

    static void WriteJson<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, JsonUtility.ToJson(value, true));
    }

    static string ProjectRelative(string path)
    {
        if (String.IsNullOrEmpty(path))
            return "";

        string full = Path.GetFullPath(path);

        if (full.StartsWith(Root, StringComparison.OrdinalIgnoreCase))
            return full.Substring(Root.Length)
                       .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                       .Replace('\\', '/');

        return path.Replace('\\', '/');
    }

    [Serializable]
    class BridgeCommand
    {
        public string id;
        public string action;
        public string timestampUtc;
    }

    [Serializable]
    class BridgeResult
    {
        public string id;
        public string action;
        public string status;
        public bool success;
        public string message;
        public string timestampUtc;
    }

    [Serializable]
    class PendingRequest
    {
        public string id;
        public string action;
        public int baselineGeneration;
        public string requestedUtc;
    }

    [Serializable]
    class BridgeState
    {
        public string bridge;
        public string compatibility;
        public string heartbeatUtc;
        public string unityVersion;
        public bool isCompiling;
        public bool isUpdating;
        public bool isPlaying;
        public string lastCommandId;
        public int compileGeneration;
        public string compileStatus;
        public bool compileSuccess;
        public int compileErrors;
        public int compileWarnings;
    }

    [Serializable]
    class CompileReport
    {
        public int generation;
        public string status;
        public bool success;
        public string startedUtc;
        public string finishedUtc;
        public int errors;
        public int warnings;
        public List<CompileMessage> messages;
    }

    [Serializable]
    class CompileMessage
    {
        public string file;
        public int line;
        public int column;
        public string type;
        public string message;
    }

    [Serializable]
    class LogEntry
    {
        public string timestampUtc;
        public string type;
        public string message;
        public string stackTrace;
    }
}
