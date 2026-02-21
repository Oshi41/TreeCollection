using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;

namespace TreeCollection.Tree
{
    public class TreeCollection<TKey, T>
    {
        private readonly ConcurrentDictionary<TKey, Node<TKey, T>> _allNodes =
            new ConcurrentDictionary<TKey, Node<TKey, T>>();

        private readonly Func<T, TKey> _keySelector;
        private readonly IEqualityComparer<T> _comparer;
        private readonly Func<T, TKey> _parentSelector;

        public TreeCollection(Func<T, TKey> keySelector, Func<T, TKey> parentSelector = null,
            IEqualityComparer<T> comparer = null)
        {
            _keySelector = keySelector;
            _comparer = comparer ?? EqualityComparer<T>.Default;
            _parentSelector = parentSelector ?? (_ => default);
        }

        public Func<T, bool> Filter { get; set; }
        public IComparer<T> Sorter { get; set; }

        public void Add(T item)
        {
            var key = _keySelector(item);
            var parentKey = _parentSelector(item);

            _allNodes.AddOrUpdate(key,
                _ =>
                {
                    var result = new Node<TKey, T>(_allNodes, _comparer, key, parentKey, item);
                    
                    Trace.TraceInformation("{0}.{1}(): New node added (id={2}, parent={3})", 
                        nameof(TreeCollection<TKey, T>),
                        nameof(Add),
                        key,
                        parentKey);
                    
                    return result;
                },
                (_, old) =>
                {
                    old.Item.Value = item;
                    
                    Trace.TraceInformation("{0}.{1}(): Node updated {2}", 
                        nameof(TreeCollection<TKey, T>),
                        nameof(Add),
                        key);
                    
                    return old;
                });
        }

        public void Remove(T item) => Remove(_keySelector(item));
        public void Remove(TKey key)
        {
            if (_allNodes.TryRemove(key, out var node))
            {
                node.Remove();
            }
        }
    }
}