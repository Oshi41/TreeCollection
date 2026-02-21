using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using LiteDB;

namespace TreeCollection.Example.Tree
{
    public class TreeView<T, TKey> : ITreeView<T, TKey>, IDisposable
    {
        private readonly LiteDatabase _db;
        private readonly ILiteCollection<T> _itemsCollection;
        private readonly ILiteCollection<TreeMetadata<TKey>> _metaCollection;
        private readonly Func<T, TKey> _keySelector;
        private readonly Func<T, TKey> _parentKeySelector;

        private Func<T, bool> _filter;
        private IComparer<T> _sorter;
        private bool _isDirty = true;

        private readonly Dictionary<(int skip, int take), TreePage<TKey, T>> _pages =
            new Dictionary<(int skip, int take), TreePage<TKey, T>>();

        public TreeView(
            Expression<Func<T, TKey>> keySelector,
            Func<T, TKey> parentKeySelector,
            string filename = null)
        {
            var fileName = filename ?? Path.GetTempFileName();
            _db = new LiteDatabase(fileName);

            _keySelector = keySelector.Compile();
            _parentKeySelector = parentKeySelector;

            _itemsCollection = _db.GetCollection<T>("items");
            _itemsCollection.EnsureIndex(keySelector);

            _metaCollection = _db.GetCollection<TreeMetadata<TKey>>("tree_meta");
            _metaCollection.EnsureIndex(x => x.Key, unique: true);
            _metaCollection.EnsureIndex(x => x.ParentKey);
            _metaCollection.EnsureIndex(x => x.Order);
            _metaCollection.EnsureIndex(x => x.IsFiltered);
        }

        public Func<T, bool> Filter
        {
            get => _filter;
            set
            {
                if (_filter != value)
                {
                    _filter = value;
                    _isDirty = true;
                    NotifyFilterChanged();
                }
            }
        }

        public IComparer<T> Sorter
        {
            get => _sorter;
            set
            {
                if (_sorter != value)
                {
                    _sorter = value;
                    _isDirty = true;
                    NotifyReordered();
                }
            }
        }

        public void Add(T item)
        {
            var key = _keySelector(item);
            _itemsCollection.Upsert(item);
            _isDirty = true;

            RebuildIfNeeded();
            NotifyItemAdded(key, item);
        }

        public void Remove(T item)
        {
            Remove(_keySelector(item));
        }

        public void Remove(TKey key)
        {
            var item = _itemsCollection.FindById(new BsonValue(key));
            if (item != null)
            {
                _itemsCollection.Delete(new BsonValue(key));
                _metaCollection.Delete(new BsonValue(key));
                _isDirty = true;

                NotifyItemRemoved(key, item);
            }
        }

        public ITreePage<TKey, T> GetPage(int skip, int take)
        {
            RebuildIfNeeded();

            if (!_pages.TryGetValue((skip, take), out var page))
            {
                page = new TreePage<TKey, T>(skip, take);
                _pages[(skip, take)] = page;
            }

            page.Clear();

            var nodes = _metaCollection
                .Find(m => m.IsFiltered)
                .OrderBy(m => m.Order)
                .Skip(skip)
                .Take(take);

            foreach (var meta in nodes)
            {
                var node = new TreeNode<TKey, T>(meta.Key, _metaCollection, _itemsCollection, _keySelector);
                page.AddNode(node);
            }

            return page;
        }

        private void RebuildIfNeeded()
        {
            if (!_isDirty) return;

            _metaCollection.DeleteAll();

            var allItems = _itemsCollection.FindAll().ToList();

            // Build hierarchy
            var itemsByKey = allItems.ToDictionary(_keySelector);
            var itemsByParent = allItems
                .GroupBy(_parentKeySelector)
                .ToDictionary(g => g.Key, g => g.ToList());

            long order = 0;
            var processed = new HashSet<TKey>();

            void ProcessNode(T item, TKey parentKey, int level, string parentPath)
            {
                var key = _keySelector(item);
                if (processed.Contains(key)) return; // Prevent cycles

                processed.Add(key);

                var path = string.IsNullOrEmpty(parentPath)
                    ? $"/{key}"
                    : $"{parentPath}/{key}";

                var isFiltered = _filter?.Invoke(item) ?? true;

                var meta = new TreeMetadata<TKey>
                {
                    Key = key,
                    ParentKey = parentKey,
                    Order = order++,
                    IsFiltered = isFiltered,
                    Level = level,
                    Path = path
                };

                _metaCollection.Insert(meta);

                // Process children
                if (itemsByParent.TryGetValue(key, out var children))
                {
                    var childList = children.ToList();

                    if (_sorter != null)
                    {
                        childList.Sort(_sorter);
                    }

                    foreach (var child in childList)
                    {
                        ProcessNode(child, key, level + 1, path);
                    }
                }
            }

            // Find root items (items with no parent or parent not in collection)
            var roots = allItems
                .Where(item =>
                {
                    var parentKey = _parentKeySelector(item);
                    return Equals(parentKey, default(TKey)) || !itemsByKey.ContainsKey(parentKey);
                })
                .ToList();

            if (_sorter != null)
            {
                roots.Sort(_sorter);
            }

            foreach (var root in roots)
            {
                ProcessNode(root, default(TKey), 0, "");
            }

            _isDirty = false;
        }

        public IEnumerator<ITreeNode<T, TKey>> GetEnumerator()
        {
            RebuildIfNeeded();

            var nodes = _metaCollection
                .Find(m => m.IsFiltered)
                .OrderBy(m => m.Order);

            foreach (var meta in nodes)
            {
                yield return new TreeNode<TKey, T>(meta.Key, _metaCollection, _itemsCollection, _keySelector);
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private void NotifyItemAdded(TKey key, T item)
        {
            var args = new ItemChangedEventArgs<TKey, T>(key, item, ChangeType.Added);
            foreach (var page in _pages.Values)
            {
                page.NotifyChange(args);
            }
        }

        private void NotifyItemRemoved(TKey key, T item)
        {
            var args = new ItemChangedEventArgs<TKey, T>(key, item, ChangeType.Deleted);
            foreach (var page in _pages.Values)
            {
                page.NotifyChange(args);
            }
        }

        private void NotifyFilterChanged()
        {
            var args = new ItemChangedEventArgs<TKey, T>(default(TKey), default(T), ChangeType.Refiltered);
            foreach (var page in _pages.Values)
            {
                page.NotifyChange(args);
            }
        }

        private void NotifyReordered()
        {
            var args = new ItemChangedEventArgs<TKey, T>(default(TKey), default(T), ChangeType.Reordered);
            foreach (var page in _pages.Values)
            {
                page.NotifyChange(args);
            }
        }

        public void Dispose()
        {
            _db?.Dispose();
        }
    }
}
