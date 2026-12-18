using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(GameplayReturnsConsoleCapture))]

// One-shot verification: copy into the isolated project's PlayMode test assembly.
// This observer records real Unity warnings/errors; it never suppresses LogAssert.
public sealed class GameplayReturnsConsoleCapture : ITestRunCallback
{
    private readonly List<Entry> entries = new();
    private readonly object gate = new();
    private string folder;
    private string currentTest;
    [Serializable] private sealed class Entry { public string test, type, message, stack; }
    [Serializable] private sealed class Report
    {
        public string result;
        public int passed, failed, warnings, errors;
        public Entry[] entries;
    }

    public void RunStarted(ITest testsToRun)
    {
        folder = Environment.GetEnvironmentVariable("VWM_VERIFICATION_DIRECTORY");
        if (string.IsNullOrEmpty(folder)) return;
        lock (gate) entries.Clear();
        Application.logMessageReceivedThreaded += Record;
    }
    private void Record(string message, string stack, LogType type)
    {
        if (type == LogType.Log) return;
        lock (gate) entries.Add(new Entry { test = currentTest, type = type.ToString(), message = message, stack = stack });
    }
    public void RunFinished(ITestResult result)
    {
        if (string.IsNullOrEmpty(folder)) return;
        Application.logMessageReceivedThreaded -= Record;
        Entry[] snapshot;
        lock (gate) snapshot = entries.ToArray();
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Isolated-PlayMode-Console.json"),
            JsonUtility.ToJson(new Report { result = result.ResultState.ToString(),
                passed = result.PassCount, failed = result.FailCount,
                warnings = snapshot.Count(x => x.type == nameof(LogType.Warning)),
                errors = snapshot.Count(x => x.type != nameof(LogType.Warning)), entries = snapshot }, true));
    }
    public void TestStarted(ITest test) { if (!test.IsSuite) currentTest = test.FullName; }
    public void TestFinished(ITestResult result) { }
}
