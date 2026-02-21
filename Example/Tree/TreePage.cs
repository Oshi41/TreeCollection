using System;
using System.Collections.Generic;

namespace TreeCollection.Example.Tree
{
    public class TreePage<TKey, T> : ITreePage<TKey, T>
    {
        private readonly List<IObserver<ItemChangedEventArgs<TKey, T>>> _observers =
            new List<IObserver<ItemChangedEventArgs<TKey, T>>>();

        private readonly List<ITreeNode<TKey, T>> _nodes = new List<ITreeNode<TKey, T>>();

        public TreePage(int skip, int take)
        {
            Skip = skip;
            Take = take;
        }

        public int Skip { get; }
        public int Take { get; }

        internal void AddNode(ITreeNode<TKey, T> node)
        {
            _nodes.Add(node);
        }

        internal void NotifyChange(ItemChangedEventArgs<TKey, T> args)
        {
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(args);
            }
        }

        internal void Clear()
        {
            _nodes.Clear();
        }

        public IDisposable Subscribe(IObserver<ItemChangedEventArgs<TKey, T>> observer)
        {
            if (!_observers.Contains(observer))
            {
                _observers.Add(observer);
            }
            return new Unsubscriber(_observers, observer);
        }

        public IEnumerator<ITreeNode<TKey, T>> GetEnumerator()
        {
            return _nodes.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private class Unsubscriber : IDisposable
        {
            private readonly List<IObserver<ItemChangedEventArgs<TKey, T>>> _observers;
            private readonly IObserver<ItemChangedEventArgs<TKey, T>> _observer;

            public Unsubscriber(
                List<IObserver<ItemChangedEventArgs<TKey, T>>> observers,
                IObserver<ItemChangedEventArgs<TKey, T>> observer)
            {
                _observers = observers;
                _observer = observer;
            }

            public void Dispose()
            {
                if (_observer != null && _observers.Contains(_observer))
                {
                    _observers.Remove(_observer);
                }
            }
        }
    }
}
