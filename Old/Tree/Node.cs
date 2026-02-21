using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using TreeCollection.Property;

namespace TreeCollection.Tree
{
    public class Node<TKey, T> : IDisposable
    {
        internal readonly ConcurrentDictionary<TKey, Node<TKey, T>> _allNodes;
        internal readonly IEqualityComparer<T> _comparer;

        /// <summary>
        /// Item key
        /// </summary>
        public readonly TKey Key;

        /// <summary>
        /// Parent key
        /// </summary>
        public readonly TKey ParentKey;

        public Node(ConcurrentDictionary<TKey, Node<TKey, T>> allNodes,
            IEqualityComparer<T> comparer,
            TKey key,
            TKey parentKey,
            T item)
        {
            _allNodes = allNodes;
            _comparer = comparer;
            Key = key;
            ParentKey = parentKey;

            Order = new NotifyProperty<long>();
            IsFiltered = new NotifyProperty<bool>(true);
            Children = new NotifyProperty<ConcurrentDictionary<Node<TKey, T>, long>>(new ConcurrentDictionary<Node<TKey, T>, long>());
            Parent = new NotifyProperty<Node<TKey, T>>()
            {
                DefaultValueGetter = DefaultValueGetter,
            };
            Item = new NotifyProperty<T>(item)
            {
                Comparer = _comparer,
            };

            Item.PropertyChanged += OnItemChanged;
            Parent.PropertyChanged += OnParentChanged;
            Children.PropertyChanged += OnChildrenChanged;

            _allNodes[Key] = this;
        }

        #region Event handlers

        private Node<TKey, T> DefaultValueGetter()
        {
            if (!IsRoot && _allNodes.TryGetValue(ParentKey, out var node))
            {
                return node;
            }

            return null;
        }

        private void OnItemChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!Item.IsDirty)
                return;

            Order.IsDirty = IsFiltered.IsDirty = true;

            if (Parent.Value != null)
            {
                Parent.Value.Children.IsDirty = true;
            }
        }

        private void OnParentChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!Parent.IsDirty)
                return;

            Parent.IsDirty = false;

            if (Parent.Value == null)
                return;

            Parent.Value.Children.Value[this] = Order.Value = Parent.Value.Children.Value.Count;
            Parent.Value.Children.IsDirty = true;
        }

        private void OnChildrenChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!Children.IsDirty)
                return;

            Parallel.ForEach(Children.Value.Keys, node => { node.Order.IsDirty = node.IsFiltered.IsDirty = true; });
        }

        #endregion

        /// <summary>
        /// Item order
        /// </summary>
        public readonly NotifyProperty<long> Order;

        /// <summary>
        /// Is current item suit filters
        /// </summary>
        public readonly NotifyProperty<bool> IsFiltered;

        /// <summary>
        /// Assotiated item
        /// </summary>
        public readonly NotifyProperty<T> Item;

        /// <summary>
        /// Possible parent
        /// </summary>
        public readonly NotifyProperty<Node<TKey, T>> Parent;

        /// <summary>
        /// List of children with order
        /// </summary>
        public readonly NotifyProperty<ConcurrentDictionary<Node<TKey, T>, long>> Children;

        /// <summary>
        /// Is current node a root one
        /// </summary>
        public bool IsRoot => Equals(ParentKey, null);

        public void Remove()
        {
            Parallel.ForEach(Children.Value.Keys, node => node.Remove());

            if (Parent?.Value?.Children?.Value?.TryRemove(this, out _) == true)
            {
                Parent.Value.Children.IsDirty = true;
            }

            Dispose();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Order?.Dispose();
            IsFiltered?.Dispose();
            Item?.Dispose();
            Parent?.Dispose();
            Children?.Dispose();
        }
    }
}