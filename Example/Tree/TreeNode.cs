using System.Collections.Generic;
using System.Linq;
using LiteDB;

namespace TreeCollection.Example.Tree
{
    public class TreeNode<TKey, T> : ITreeNode<TKey, T>
    {
        private readonly ILiteCollection<TreeMetadata<TKey>> _metaCollection;
        private readonly ILiteCollection<T> _itemsCollection;
        private readonly System.Func<T, TKey> _keySelector;

        internal TreeNode(
            TKey key,
            ILiteCollection<TreeMetadata<TKey>> metaCollection,
            ILiteCollection<T> itemsCollection,
            System.Func<T, TKey> keySelector)
        {
            Key = key;
            _metaCollection = metaCollection;
            _itemsCollection = itemsCollection;
            _keySelector = keySelector;
        }

        public TKey Key { get; }

        private T _item;
        public T Item
        {
            get
            {
                if (_item == null)
                {
                    _item = _itemsCollection.FindById(new BsonValue(Key));
                }
                return _item;
            }
        }

        private TreeMetadata<TKey> _metadata;
        private TreeMetadata<TKey> Metadata
        {
            get
            {
                if (_metadata == null)
                {
                    _metadata = _metaCollection.FindById(new BsonValue(Key));
                }
                return _metadata;
            }
        }

        public bool IsFiltered => Metadata?.IsFiltered ?? false;

        public long Order => Metadata?.Order ?? 0;

        private ITreeNode<TKey, T> _parent;
        private bool _parentLoaded;
        public ITreeNode<TKey, T> Parent
        {
            get
            {
                if (!_parentLoaded)
                {
                    var meta = Metadata;
                    if (meta != null && !Equals(meta.ParentKey, default(TKey)))
                    {
                        _parent = new TreeNode<TKey, T>(meta.ParentKey, _metaCollection, _itemsCollection, _keySelector);
                    }
                    _parentLoaded = true;
                }
                return _parent;
            }
        }

        public IEnumerable<ITreeNode<TKey, T>> Children()
        {
            var children = _metaCollection
                .Find(m => m.ParentKey.Equals(Key))
                .OrderBy(m => m.Order);

            foreach (var child in children)
            {
                yield return new TreeNode<TKey, T>(child.Key, _metaCollection, _itemsCollection, _keySelector);
            }
        }
    }

    internal class TreeMetadata<TKey>
    {
        public TKey Key { get; set; }
        public TKey ParentKey { get; set; }
        public long Order { get; set; }
        public bool IsFiltered { get; set; }
        public int Level { get; set; }
        public string Path { get; set; }
    }
}
