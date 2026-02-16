using System;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

namespace SpriteGeneration.Processing
{
    /// <summary>
    /// Producer-consumer queue that moves file writes off the main thread.
    /// Main thread calls Enqueue() with encoded data; worker threads perform the actual I/O.
    /// </summary>
    public class BackgroundFileSaver : IDisposable
    {
        private struct WriteJob
        {
            public byte[] Data;
            public string Path;
        }

        private readonly ConcurrentQueue<WriteJob> _queue = new ConcurrentQueue<WriteJob>();
        private readonly ManualResetEventSlim _signal = new ManualResetEventSlim(false);
        private readonly Thread[] _workers;
        private volatile bool _shutdown;
        private int _pendingCount;

        /// <summary>
        /// Number of writes that have been enqueued but not yet completed.
        /// </summary>
        public int PendingCount => Volatile.Read(ref _pendingCount);

        public BackgroundFileSaver(int workerCount = 2)
        {
            _workers = new Thread[workerCount];
            for (int i = 0; i < workerCount; i++)
            {
                _workers[i] = new Thread(WorkerLoop)
                {
                    Name = $"BackgroundFileSaver-{i}",
                    IsBackground = true
                };
                _workers[i].Start();
            }
        }

        /// <summary>
        /// Enqueue a file write to be performed on a background thread.
        /// The byte[] data is handed off — caller should not modify it after this call.
        /// </summary>
        public void Enqueue(byte[] data, string path)
        {
            Interlocked.Increment(ref _pendingCount);
            _queue.Enqueue(new WriteJob { Data = data, Path = path });
            _signal.Set();
        }

        /// <summary>
        /// Block until all enqueued writes have completed.
        /// Call at end of generation to ensure no data loss.
        /// </summary>
        public void Flush()
        {
            // Spin-wait until all pending writes are done.
            // Use a brief sleep to avoid burning CPU.
            while (Volatile.Read(ref _pendingCount) > 0)
            {
                Thread.Sleep(10);
            }
        }

        public void Dispose()
        {
            _shutdown = true;
            _signal.Set(); // Wake workers so they see the shutdown flag

            foreach (var worker in _workers)
            {
                worker.Join(5000); // Wait up to 5s per worker
            }

            _signal.Dispose();
        }

        private void WorkerLoop()
        {
            while (!_shutdown)
            {
                if (_queue.TryDequeue(out WriteJob job))
                {
                    try
                    {
                        Core.SpriteGenerationPipeline.WriteFileWithRetry(job.Path, job.Data);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[BackgroundFileSaver] Failed to write {job.Path}: {ex.Message}");
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _pendingCount);
                    }
                }
                else
                {
                    // No work available — wait for signal or timeout
                    _signal.Reset();

                    // Double-check after reset to avoid missed signal race
                    if (_queue.IsEmpty && !_shutdown)
                    {
                        _signal.Wait(100);
                    }
                }
            }

            // Drain remaining jobs on shutdown
            while (_queue.TryDequeue(out WriteJob job))
            {
                try
                {
                    Core.SpriteGenerationPipeline.WriteFileWithRetry(job.Path, job.Data);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[BackgroundFileSaver] Shutdown drain failed for {job.Path}: {ex.Message}");
                }
                finally
                {
                    Interlocked.Decrement(ref _pendingCount);
                }
            }
        }
    }
}
