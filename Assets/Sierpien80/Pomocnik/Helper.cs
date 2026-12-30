using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Sierpien80.Pomocnik
{
    /// <summary>
    /// Pozwala prowadzić projekt bez klikania w edytorze. Czyta polecenia z pliku Raport/polecenie.txt (jedno w wierszu;
    /// „stop” działa od razu: przerywa grę i czyści kolejkę),
    /// wykonuje je po kolei i zapisuje w folderze Raport stan, dziennik i błędy kompilacji.
    /// Nie zależy od reszty kodu, więc działa także wtedy, gdy reszta się nie kompiluje.
    /// </summary>
    [InitializeOnLoad]
    public static class Helper
    {
        private const string QueueKey = "Sierpien80.Pomocnik.Kolejka";
        private const double PollS = 1;

        private static readonly string Folder = Path.Combine(Directory.GetCurrentDirectory(), "Raport");
        private static readonly object LogLock = new object();
        private static double nextPollS;
        private static double nextStateS;
        private static string lastResult = "";

        static Helper()
        {
            Directory.CreateDirectory(Folder);
            Application.logMessageReceivedThreaded += WriteLog;
            CompilationPipeline.compilationStarted += _ => SafeDelete("bledy.txt");
            CompilationPipeline.assemblyCompilationFinished += WriteCompilerMessages;
            EditorApplication.update += Update;
            Append("dziennik.txt", $"--- wczytano kod edytora {DateTime.Now:HH:mm:ss}, Unity {Application.unityVersion}, platforma {EditorUserBuildSettings.activeBuildTarget}\n");
        }

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now >= nextStateS)
            {
                nextStateS = now + 3;
                WriteState();
            }
            if (now < nextPollS || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            nextPollS = now + PollS;
            ReadCommands();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            var queue = Queue;
            if (queue.Count == 0)
            {
                return;
            }
            string command = queue[0];
            // Kolejka przeżywa przeładowanie kodu, więc polecenie znika z niej, zanim zacznie działać.
            Queue = queue.Skip(1).ToList();
            Run(command);
        }

        private static void ReadCommands()
        {
            string path = Path.Combine(Folder, "polecenie.txt");
            if (!File.Exists(path))
            {
                return;
            }
            try
            {
                var lines = File.ReadAllLines(path).Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith("#")).ToList();
                File.Delete(path);
                if (lines.Remove("stop"))
                {
                    // Porzuca wszystko, co czekało, i wychodzi z trybu gry.
                    Queue = new List<string>();
                    EditorApplication.ExitPlaymode();
                }
                Queue = Queue.Concat(lines).ToList();
                Append("dziennik.txt", $"{DateTime.Now:HH:mm:ss} przyjęto polecenia: {string.Join(" | ", lines)}\n");
            }
            catch (IOException)
            {
                // Plik jest jeszcze zapisywany. Wrócimy do niego za chwilę.
            }
        }

        private static void Run(string command)
        {
            Append("dziennik.txt", $"{DateTime.Now:HH:mm:ss} >>> {command}\n");
            lastResult = "trwa: " + command;
            WriteState();
            try
            {
                switch (command)
                {
                    case "odswiez":
                        AssetDatabase.Refresh();
                        break;
                    case string unpack when unpack.StartsWith("rozpakuj "):
                        Unpack(unpack.Substring("rozpakuj ".Length));
                        break;
                    case "graj":
                        EditorApplication.EnterPlaymode();
                        break;
                    case "android":
                        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                        break;
                    case "komputer":
                        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
                        break;
                    default:
                        Invoke(command);
                        break;
                }
                lastResult = $"gotowe {DateTime.Now:HH:mm:ss}: {command}";
            }
            catch (Exception exception)
            {
                Exception inner = exception is TargetInvocationException && exception.InnerException != null ? exception.InnerException : exception;
                lastResult = $"błąd {DateTime.Now:HH:mm:ss}: {command}: {inner.Message}";
                Append("dziennik.txt", inner + "\n");
            }
            Append("dziennik.txt", $"{DateTime.Now:HH:mm:ss} <<< {lastResult}\n");
            WriteState();
        }

        /// <summary>Rozpakowuje paczkę z nowymi plikami projektu do folderu projektu i wczytuje zmiany.</summary>
        private static void Unpack(string archivePath)
        {
            string root = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar;
            int count = 0;
            using (ZipArchive archive = ZipFile.OpenRead(archivePath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (entry.Name.Length == 0 || !target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                    count++;
                }
            }
            File.Delete(archivePath);
            Append("dziennik.txt", $"rozpakowano {count} plików z {archivePath}\n");
            AssetDatabase.Refresh();
        }

        /// <summary>Woła metodę statyczną podaną jako „Przestrzen.Klasa.Metoda argument”.</summary>
        private static void Invoke(string command)
        {
            string[] parts = command.Split(new[] { ' ' }, 2);
            int dot = parts[0].LastIndexOf('.');
            if (dot < 0)
            {
                throw new ArgumentException("nieznane polecenie");
            }
            string typeName = parts[0].Substring(0, dot);
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(typeName)).FirstOrDefault(found => found != null)
                ?? throw new ArgumentException("nie ma klasy " + typeName);
            MethodInfo method = type.GetMethod(parts[0].Substring(dot + 1), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new ArgumentException("nie ma metody " + parts[0]);
            method.Invoke(null, method.GetParameters().Length == 0 ? null : new object[] { parts.Length > 1 ? parts[1] : "" });
        }

        private static List<string> Queue
        {
            get => SessionState.GetString(QueueKey, "").Split('\n').Where(line => line.Length > 0).ToList();
            set => SessionState.SetString(QueueKey, string.Join("\n", value));
        }

        private static void WriteState()
        {
            var text = new StringBuilder();
            text.AppendLine($"czas {DateTime.Now:HH:mm:ss}");
            text.AppendLine($"kompiluje {EditorApplication.isCompiling}, importuje {EditorApplication.isUpdating}, gra {EditorApplication.isPlaying}, błędy kompilacji {EditorUtility.scriptCompilationFailed}");
            text.AppendLine($"platforma {EditorUserBuildSettings.activeBuildTarget}");
            text.AppendLine("w kolejce: " + string.Join(" | ", Queue));
            text.AppendLine("ostatnio: " + lastResult);
            try
            {
                File.WriteAllText(Path.Combine(Folder, "stan.txt"), text.ToString());
            }
            catch (IOException)
            {
                // Ktoś właśnie czyta plik.
            }
        }

        private static void WriteCompilerMessages(string assembly, CompilerMessage[] messages)
        {
            var errors = messages.Where(message => message.type == CompilerMessageType.Error).Select(message => $"{message.file}({message.line},{message.column}): {message.message}").ToList();
            if (errors.Count > 0)
            {
                Append("bledy.txt", Path.GetFileName(assembly) + "\n" + string.Join("\n", errors) + "\n");
            }
        }

        private static void WriteLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log && message.Length > 2000)
            {
                message = message.Substring(0, 2000) + "…";
            }
            string where = type == LogType.Log || type == LogType.Warning ? "" : "\n" + stack;
            Append("dziennik.txt", $"{DateTime.Now:HH:mm:ss} [{type}] {message}{where}\n");
        }

        private static void Append(string name, string text)
        {
            lock (LogLock)
            {
                try
                {
                    File.AppendAllText(Path.Combine(Folder, name), text);
                }
                catch (IOException)
                {
                    // Dziennik jest pomocniczy: jego brak nie może niczego zatrzymać.
                }
            }
        }

        private static void SafeDelete(string name)
        {
            try
            {
                File.Delete(Path.Combine(Folder, name));
            }
            catch (IOException)
            {
                // Zostanie poprzednia treść.
            }
        }
    }
}
