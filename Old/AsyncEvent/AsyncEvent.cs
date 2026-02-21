using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace TreeCollection.AsyncEvent
{
    public class AsyncEvent<T> : IDisposable
    {
        internal readonly ConcurrentDictionary<object, Func<AsyncEventArgs<T>, Task>> Listeners = new ConcurrentDictionary<object, Func<AsyncEventArgs<T>, Task>>();

        public async Task<AsyncEventArgs<T>> RunAsync(T arg, ParallelOptions opts = null)
        {
            var e = new AsyncEventArgs<T>(arg, opts);

            _ = Task.Run(() => Parallel.ForEach(Listeners.Values, Loop));
            e.OnCompleted();

            await e;
            return e;

            async void Loop(Func<AsyncEventArgs<T>, Task> handler, ParallelLoopState state, long index)
            {
                try
                {
                    await handler(e);
                    e.OnSuccess();
                }
                catch (Exception ex)
                {
                    e.OnFail(ex);
                }
            }
        }

        /// <summary>
        /// Adding async handler
        /// </summary>
        /// <param name="handler">Hadler will be executed in parallel</param>
        /// <param name="once">Should fire only once</param>
        /// <returns>True if handler was added, false if already exists</returns>
        public bool AddHandler(Func<AsyncEventArgs<T>, Task> handler, bool once = false)
        {
            if (Listeners.ContainsKey(handler))
                return false;

            var actual = !once
                ? handler
                : ExecuteOnce;

            Listeners.TryAdd(handler, actual);
            return true;

            async Task ExecuteOnce(AsyncEventArgs<T> arg)
            {
                try
                {
                    await handler(arg);
                }
                finally
                {
                    Listeners.TryRemove(handler, out _);
                }
            }
        }
        public bool AddHandler(Action<AsyncEventArgs<T>> handler, bool once = false)
        {
            if (Listeners.ContainsKey(handler)) return false;
            
            Listeners[handler] = args => Task.Run(() =>
            {
                try
                {
                    handler(args);
                }
                finally
                {
                    if (once)
                    {
                        Listeners.TryRemove(handler, out _);
                    }
                }
            });
            
            return true;
        }
        

        /// <summary>
        /// Remove handler from subscriptions
        /// </summary>
        /// <param name="handler">Handler we want to remove</param>
        /// <returns>True if handler removed, false if not found</returns>
        public bool RemoveHandler(Func<AsyncEventArgs<T>, Task> handler)
        {
            return Listeners.TryRemove(handler, out _);
        }
        public bool RemoveHandler(Action<AsyncEventArgs<T>> handler)
        {
            return Listeners.TryRemove(handler, out _);
        }

        public static AsyncEvent<T> operator +(AsyncEvent<T> e, Func<AsyncEventArgs<T>, Task> handler)
        {
            e?.AddHandler(handler, false);
            return e;
        }
        public static AsyncEvent<T> operator +(AsyncEvent<T> e, Action<AsyncEventArgs<T>> handler)
        {
            e?.AddHandler(handler, false);
            return e;
        }
        public static AsyncEvent<T> operator -(AsyncEvent<T> e, Action<AsyncEventArgs<T>> handler)
        {
            e?.RemoveHandler(handler);
            return e;
        }
        public static AsyncEvent<T> operator -(AsyncEvent<T> e, Func<AsyncEventArgs<T>, Task> handler)
        {
            e?.RemoveHandler(handler);
            return e;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Listeners.Clear();
        }
    }
}