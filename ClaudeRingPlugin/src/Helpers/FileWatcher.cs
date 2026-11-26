namespace Loupedeck.ClaudeRingPlugin
{
    using System;
    using System.IO;
    using System.Threading;

    // Watches files that match a pattern in one folder. Calls onChanged once the files have been quiet for 300 ms,
    // because programs often save in several steps (temp file, rename, write).
    internal sealed class FileWatcher : IDisposable
    {
        private const Int32 DebounceMs = 300;

        private readonly FileSystemWatcher _watcher;

        private readonly Timer _timer;

        private FileWatcher(String folder, String pattern, Action onChanged)
        {
            this._timer = new Timer(_ => RunSafely(folder, onChanged), null, Timeout.Infinite, Timeout.Infinite);
            this._watcher = new FileSystemWatcher(folder, pattern)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            this._watcher.Changed += this.OnChanged;
            this._watcher.Created += this.OnChanged;
            this._watcher.Deleted += this.OnChanged;
            this._watcher.Renamed += this.OnChanged;
            this._watcher.Error += (_, e) => PluginLog.Error(e.GetException(), $"Слежение за {folder} прервалось");
            this._watcher.EnableRaisingEvents = true;
        }

        // Watches one file.
        public static FileWatcher Start(String path, Action onChanged) =>
            Start(Path.GetDirectoryName(path), Path.GetFileName(path), onChanged);

        // Null when the folder does not exist or cannot be watched: then changes are not seen.
        public static FileWatcher Start(String folder, String pattern, Action onChanged)
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    PluginLog.Info($"Папки {folder} нет, изменения в ней не отслеживаются");
                    return null;
                }
                var watcher = new FileWatcher(folder, pattern, onChanged);
                PluginLog.Info($"Слежу за {Path.Combine(folder, pattern)}");
                return watcher;
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Не удалось следить за {folder}");
                return null;
            }
        }

        public void Dispose()
        {
            this._watcher.Dispose();
            this._timer.Dispose();
        }

        // Every event moves the timer, so only the last event of a burst counts.
        private void OnChanged(Object sender, FileSystemEventArgs e)
        {
            try
            {
                this._timer.Change(DebounceMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
                // The plugin is unloading.
            }
        }

        private static void RunSafely(String folder, Action onChanged)
        {
            try
            {
                onChanged();
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Ошибка при обработке изменений в {folder}");
            }
        }
    }
}
