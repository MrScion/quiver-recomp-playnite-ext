using System;
using System.IO;
using System.Threading;
using QuiverLibrary.Core.Executables;

namespace QuiverLibrary.Core.Achievements
{
    /// <summary>
    /// Watches a running recomp's achievements file and reports each change, so what is unlocked reaches the CSV during
    /// the game. It looks at the file's size and date instead of using FileSystemWatcher: the file (even its folder) may
    /// not exist until the first unlock, and some apps replace it instead of writing to it.
    /// </summary>
    public sealed class AchievementsFileWatcher : IDisposable
    {
        public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(1);

        private readonly string _appDir;
        private readonly AchievementsInfo _info;
        private readonly Action _changed;
        private readonly Action<Exception> _failed;
        private readonly object _lock = new object();
        private Timer _timer;
        private string _reported;
        private bool _disposed;

        /// <param name="changed">Called from a background thread, never twice at the same time.</param>
        /// <param name="failed">Called when <paramref name="changed"/> throws; the change is tried again.</param>
        public AchievementsFileWatcher(string appDir, AchievementsInfo info, Action changed, Action<Exception> failed = null)
        {
            _appDir = appDir;
            _info = info;
            _changed = changed ?? throw new ArgumentNullException(nameof(changed));
            _failed = failed;
            _reported = Stamp();
        }

        public void Start()
        {
            lock (_lock)
            {
                if (!_disposed && _timer == null)
                {
                    _timer = new Timer(_ => Check(), null, DefaultInterval, DefaultInterval);
                }
            }
        }

        /// <summary>Reports the file if it changed since the last report; true when it did.</summary>
        public bool Check()
        {
            // A read slower than the interval: the next tick looks again.
            if (!Monitor.TryEnter(_lock))
            {
                return false;
            }

            try
            {
                if (_disposed)
                {
                    return false;
                }

                var stamp = Stamp();
                if (stamp == null || stamp == _reported)
                {
                    return false;
                }

                _changed();
                _reported = stamp;
                return true;
            }
            catch (Exception e)
            {
                _failed?.Invoke(e);
                return false;
            }
            finally
            {
                Monitor.Exit(_lock);
            }
        }

        /// <summary>Waits for a report in progress, so nothing is written after it.</summary>
        public void Dispose()
        {
            lock (_lock)
            {
                _disposed = true;
                _timer?.Dispose();
                _timer = null;
            }
        }

        private string Stamp()
        {
            try
            {
                var path = RecompAchievements.FindFile(_appDir, _info);
                if (path == null)
                {
                    return null;
                }

                var file = new FileInfo(path);
                return file.Exists ? path + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
