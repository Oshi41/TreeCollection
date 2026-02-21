using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using TreeCollection.AsyncEvent;

namespace TreeCollection.Property
{
    public class NotifyProperty<T> : IDisposable, INotifyPropertyChanged
    {
        private readonly T _original;
        private readonly object _lock = new object();
        private readonly AsyncEvent<PropertyChangedEventArgs> _propChangedEvent = new AsyncEvent<PropertyChangedEventArgs>();
        
        private T _value;
        private bool _dirty;
        private IEqualityComparer<T> _comparer = EqualityComparer<T>.Default;
        private TimeSpan _debounce = TimeSpan.Zero;

        public NotifyProperty(T original = default(T))
        {
            _original = original;
            _value = original;
        }
        
        private Task _delayed;

        public IEqualityComparer<T> Comparer
        {
            get => Volatile.Read(ref _comparer);
            set
            {
                var comparer = value ?? EqualityComparer<T>.Default;
                if (Equals(_comparer, value))
                    return;
                
                Volatile.Write(ref _comparer, comparer);
                RisePropertyChanged();
            }
        }

        public TaskScheduler Scheduler { get; set; }

        public Func<T> DefaultValueGetter
        {
            get;
            set;
        }

        public TimeSpan Debounce
        {
            get => _debounce;
            set
            {
                if (Equals(_debounce, value))
                    return;
                
                _debounce = value.Duration();
                RisePropertyChanged();
            }
        }

        public T Value
        {
            get
            {
                if (DefaultValueGetter != null && Equals(_value, default(T)))
                {
                    SetValue(DefaultValueGetter());
                }

                return _value;
            }
            set
            {
                if (Comparer.Equals(_value, value))
                    return;

                if (Debounce > TimeSpan.Zero)
                {
                    _delayed?.Dispose();
                    _delayed = Task.Factory.StartNew(arg =>
                    {
                        if (arg is T v)
                        {
                            SetValue(v);
                        }
                    }, value, CancellationToken.None, TaskCreationOptions.None, Scheduler ?? TaskScheduler.Default);
                }
                else
                {
                    SetValue(value);
                }
            }
        }

        private void SetValue(T v)
        {
            if (Comparer.Equals(_value, v)) return;

            lock (_lock)
            {
                _value = v;
            }
            
            RisePropertyChanged(nameof(Value));

            IsDirty = true;
        }

        public bool IsDirty
        {
            get => _dirty;
            set
            {
                if (IsDirty == value)
                    return;
                
                Volatile.Write(ref _dirty , value);
                RisePropertyChanged();
            }
        }
        
        /// <inheritdoc />
        public void Dispose()
        {
            _propChangedEvent?.Dispose();
            Value = default(T);
            IsDirty = false;
            Comparer = null;
        }

        public event PropertyChangedEventHandler PropertyChanged
        {
            add
            {
                var handler = value;
                if (handler == null)
                     return;
                
                if (_propChangedEvent.Listeners.ContainsKey(handler)) return;

                _propChangedEvent.Listeners[handler] = evt =>
                {
                    handler.Invoke(this, evt.Value);
                    return Task.CompletedTask;
                };
            }
            remove => _propChangedEvent.Listeners.TryRemove(value, out _);
        }

        protected void RisePropertyChanged([CallerMemberName] string propertyName = null)
        {
            var e = new PropertyChangedEventArgs(propertyName);
            _ = _propChangedEvent.RunAsync(e);
        }
    }
}