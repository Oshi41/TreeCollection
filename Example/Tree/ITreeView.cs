using System;

namespace TreeCollection.Example
{
    public interface ITreeView<T, TKey>
    {
        Func<T, bool> Filter { get; set; }
        IComparable<T> Sorter { get; set; }

        void Add(T item);
        void Remove(T item);
        void Remove(TKey key);
    }
}