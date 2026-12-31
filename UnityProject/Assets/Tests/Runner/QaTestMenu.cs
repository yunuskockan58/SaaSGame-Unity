using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace SaaSGame.Tests.Runner
{
    /// <summary>Runs the test suites from the SaaSGame menu and writes a plain summary to Logs/QaTestResults.txt.</summary>
    [InitializeOnLoad]
    public static class QaTestMenu
    {
        private static readonly TestRunnerApi Api;
        private static string ResultPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "QaTestResults.txt"));

        static QaTestMenu()
        {
            Api = ScriptableObject.CreateInstance<TestRunnerApi>();
            Api.RegisterCallbacks(new Callbacks());
        }

        [MenuItem("SaaSGame/QA/Run EditMode Tests")]
        public static void RunEditMode() => Run(TestMode.EditMode);

        [MenuItem("SaaSGame/QA/Run PlayMode Tests")]
        public static void RunPlayMode() => Run(TestMode.PlayMode);

        private static void Run(TestMode mode)
        {
            File.AppendAllText(ResultPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} START {mode}\n");
            Api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
        }

        private static void AppendFailures(ITestResultAdaptor result, StringBuilder sb)
        {
            if (result.HasChildren)
            {
                foreach (var child in result.Children) AppendFailures(child, sb);
                return;
            }
            if (result.TestStatus == TestStatus.Failed)
                sb.Append("  FAIL ").Append(result.FullName).Append('\n').Append(result.Message).Append('\n').Append(result.StackTrace).Append('\n');
        }

        private class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var sb = new StringBuilder();
                sb.Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} DONE passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount} seconds={result.Duration:F1}\n");
                AppendFailures(result, sb);
                File.AppendAllText(ResultPath, sb.ToString());
            }
        }
    }
}
