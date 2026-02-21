using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace TreeCollection.AsyncEvent
{
    public class AsyncEventArgs<T> : EventArgs
    {
        private readonly DateTime _started;
        private TimeSpan _duration = TimeSpan.Zero;
        private long _executed = 0;
        private bool _running = true;

        public AsyncEventArgs(T value, ParallelOptions options = null)
        {
            Value = value;
            Options = options ?? new ParallelOptions();
            TaskCompletionSource = new TaskCompletionSource<long>();
            _started = DateTime.UtcNow;

            if (Options.TaskScheduler == null)
                Options.TaskScheduler = TaskScheduler.Current;
        }

        #region internals

        internal TaskCompletionSource<long> TaskCompletionSource { get; }

        internal void OnSuccess()
        {
            if (IsRunning)
            {
                var count = Interlocked.Increment(ref _executed);
                Trace.TraceInformation("{0}.{1}(): Loop executed, {2} total", nameof(AsyncEventArgs<T>),
                    nameof(OnSuccess), count);
            }
        }

        internal void OnFail(Exception e)
        {
            if (IsRunning)
            {
                TaskCompletionSource.TrySetException(e);
                Trace.TraceInformation("{0}.{1}(): Loop failed: {2}", nameof(AsyncEventArgs<T>), nameof(OnFail), e);
            }
        }

        internal void OnCompleted()
        {
            if (IsRunning)
            {
                IsRunning = false;
                var count = Volatile.Read(ref _executed);
                TaskCompletionSource.TrySetResult(count);
                _duration = DateTime.UtcNow - _started;

                Trace.TraceInformation("{0}.{1}(): Loop completed with {2} for {3}",
                    nameof(AsyncEventArgs<T>),
                    nameof(OnCompleted),
                    TaskCompletionSource.Task.IsFaulted ? "error" : "completed",
                    _duration);
            }
        }

        #endregion

        public T Value { get; }

        public bool IsRunning
        {
            get => Volatile.Read(ref _running);
            internal set
            {
                if (!IsRunning || value) return;

                Volatile.Write(ref value, false);
            }
        }

        public ParallelOptions Options { get; }

        public TaskAwaiter<long> GetAwaiter()
        {
            return TaskCompletionSource.Task.GetAwaiter();
        }
    }
}