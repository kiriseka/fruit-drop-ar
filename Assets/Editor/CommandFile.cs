using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

/// <summary>
/// Development tool, not part of the game. Runs the project's own editor tools from a text file, so a script
/// outside Unity can start sim tests, automated tests, generators and builds while the editor is in the background.
/// Write one command per line to Temp/Command.txt; it is read within half a second and removed. The commands are:
/// <b>refresh</b> (import and compile what changed), <b>sim a,b,c</b> (sim scenarios), <b>apk path</b> and
/// <b>xcode path</b> (where the next build goes), <b>version 2.0.0 13</b> (version and build number for both phones),
/// <b>stop</b> (leave Play mode), or the name of an item in the <b>Fruit Drop</b> menu. Only that menu can be reached this way.
/// Results go to Temp/Command.log, compile errors to Temp/Compile.log.
/// </summary>
[InitializeOnLoad]
public static class CommandFile
{
    const string k_CommandPath = "Temp/Command.txt";
    const string k_LogPath = "Temp/Command.log";
    const string k_CompileLogPath = "Temp/Compile.log";
    const string k_QueueKey = "CommandFile.Queue";

    static double s_NextCheck;

    static CommandFile()
    {
        EditorApplication.update += Update;
        CompilationPipeline.compilationStarted += _ => File.WriteAllText(k_CompileLogPath, "Compiling\n");
        CompilationPipeline.assemblyCompilationFinished += (assembly, messages) =>
        {
            foreach (var message in messages)
            {
                if (message.type == CompilerMessageType.Error)
                    File.AppendAllText(k_CompileLogPath, $"ERROR {message.message}\n");
            }
        };
        CompilationPipeline.compilationFinished += _ => File.AppendAllText(k_CompileLogPath, "Compiled\n");
        File.AppendAllText(k_LogPath, "Scripts loaded\n");
    }

    static void Update()
    {
        if (EditorApplication.timeSinceStartup < s_NextCheck)
            return;

        s_NextCheck = EditorApplication.timeSinceStartup + 0.5;

        // The rest of a list waits here while a refresh compiles and reloads the scripts.
        string queue = SessionState.GetString(k_QueueKey, "");
        if (File.Exists(k_CommandPath))
        {
            try
            {
                queue += File.ReadAllText(k_CommandPath) + "\n";
                File.Delete(k_CommandPath);
            }
            catch (IOException)
            {
                // Still being written; it is read on the next check.
                return;
            }
        }

        var commands = new List<string>();
        foreach (string line in queue.Split('\n'))
        {
            if (line.Trim() != "")
                commands.Add(line.Trim());
        }

        if (commands.Count == 0)
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            SessionState.SetString(k_QueueKey, string.Join("\n", commands));
            return;
        }

        string command = commands[0];
        commands.RemoveAt(0);
        SessionState.SetString(k_QueueKey, string.Join("\n", commands));
        try
        {
            string result = Run(command);
            File.AppendAllText(k_LogPath, $"{command}: {result}\n");
        }
        catch (Exception e)
        {
            File.AppendAllText(k_LogPath, $"{command}: FAIL {e.Message}\n");
        }
    }

    static string Run(string command)
    {
        int space = command.IndexOf(' ');
        string name = space < 0 ? command : command.Substring(0, space);
        string argument = space < 0 ? "" : command.Substring(space + 1).Trim();
        switch (name)
        {
            case "refresh":
                AssetDatabase.Refresh();
                return EditorApplication.isCompiling ? "compiling" : "nothing to compile";

            case "sim":
                SimTestDriver.RunQueue(argument);
                return "started";

            case "stop":
                EditorApplication.ExitPlaymode();
                return "leaving Play mode";

            case "apk":
                BuildTools.apkPath = argument;
                return "set";

            case "xcode":
                BuildTools.xcodePath = argument;
                return "set";

            case "version":
                string[] parts = argument.Split(' ');
                PlayerSettings.bundleVersion = parts[0];
                PlayerSettings.Android.bundleVersionCode = int.Parse(parts[1]);
                PlayerSettings.iOS.buildNumber = parts[1];
                AssetDatabase.SaveAssets();
                return $"{PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})";
        }

        return EditorApplication.ExecuteMenuItem($"Fruit Drop/{command}") ? "done" : "FAIL no such menu item";
    }
}
