using System;
using System.Collections.Generic;
using System.Threading;

namespace SpiritIslandReplay
{
    /// A thread that does one thing after the other, next to the game.
    internal sealed class Worker : IDisposable
    {
        public sealed class Job<T> { public volatile bool Done; public T Result; public Exception Error; }

        private readonly Queue<Action> jobs = new Queue<Action>();
        private bool over;

        public Worker() => new Thread(Run, 64 << 20) { IsBackground = true, Name = "Replay", Priority = ThreadPriority.BelowNormal }.Start();

        private void Run()
        {
            while (true)
            {
                Action job;
                lock (jobs)
                {
                    while (jobs.Count == 0) { if (over) return; Monitor.Wait(jobs); }
                    job = jobs.Dequeue();
                }
                job();
            }
        }

        public Job<T> Do<T>(Func<T> what)
        {
            var job = new Job<T>();
            lock (jobs)
            {
                jobs.Enqueue(() => { try { job.Result = what(); } catch (Exception e) { job.Error = e; } job.Done = true; });
                Monitor.Pulse(jobs);
            }
            return job;
        }

        /// What has not begun yet is not done any more.
        public void Dispose() { lock (jobs) { over = true; jobs.Clear(); Monitor.Pulse(jobs); } }
    }
}
