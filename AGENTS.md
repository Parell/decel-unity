## Unity 2020.3 / Codex bridge

After every edit under `Assets/`, `Packages/`, or `ProjectSettings/`, run `py Tools/unity_bridge/unity_bridge.py sync`; never rely on Unity window focus. After C# changes, do not report completion until Unity returns a finished successful compile. On failure, inspect `py Tools/unity_bridge/unity_bridge.py status` and `py Tools/unity_bridge/unity_bridge.py errors`, fix the errors, and repeat `sync`.
