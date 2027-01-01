namespace TervForge.HtmlRenderer;

using System.Collections;
using System.Linq;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

public sealed partial class HtmlRenderer
{
    /// <summary>
    /// The style map of an element: its computed values by (case-insensitive) property name, the
    /// way a dictionary of string to string has them. A layout asks every map for dozens of
    /// properties it mostly does not have, so a map keeps, rather than a hash table, which
    /// properties it has as bits by the property's number (see <see cref="StylePropertyIds"/>) and
    /// their values in the order of those numbers: a property it lacks is one bit test, and one it
    /// has is found by counting the bits before it, without hashing its name.
    /// </summary>
    internal sealed partial class StyleMap : IDictionary<string, string>, IReadOnlyDictionary<string, string>
    {
        // the properties the map has, a bit per property number
        private ulong[] _present = [];
        // their values, in the order of the property numbers
        private string[] _values = [];
        private int _count;

        public StyleMap()
        {
        }

        /// <summary>A map with the entries of <paramref name="source"/>.</summary>
        public StyleMap(IEnumerable<KeyValuePair<string, string>> source)
        {
            if (source is StyleMap map)
            {
                CopyEntriesFrom(map);
                return;
            }

            foreach (var (name, value) in source)
            {
                this[name] = value;
            }
        }

        public int Count => _count;

        bool ICollection<KeyValuePair<string, string>>.IsReadOnly => false;

        public string this[string key]
        {
            get => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException(key);
            set => Set(StylePropertyIds.Get(key), value);
        }

        public ICollection<string> Keys => [.. Entries().Select(static entry => entry.Key)];

        public ICollection<string> Values => [.. Entries().Select(static entry => entry.Value)];

        IEnumerable<string> IReadOnlyDictionary<string, string>.Keys => Keys;

        IEnumerable<string> IReadOnlyDictionary<string, string>.Values => Values;

        public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value)
        {
            var index = IndexOf(StylePropertyIds.Get(key));

            if (index < 0)
            {
                value = null;
                return false;
            }

            value = _values[index];
            return true;
        }

        public string? GetValueOrDefault(string key) => TryGetValue(key, out var value) ? value : null;

        public string GetValueOrDefault(string key, string defaultValue) => TryGetValue(key, out var value) ? value : defaultValue;

        public bool ContainsKey(string key) => IndexOf(StylePropertyIds.Get(key)) >= 0;

        public void Add(string key, string value)
        {
            if (!TryAdd(key, value))
            {
                throw new ArgumentException($"The map has {key} already.", nameof(key));
            }
        }

        public bool TryAdd(string key, string value)
        {
            var id = StylePropertyIds.Get(key);

            if (IndexOf(id) >= 0)
            {
                return false;
            }

            Set(id, value);
            return true;
        }

        public bool Remove(string key) => Remove(key, out _);

        public bool Remove(string key, [MaybeNullWhen(false)] out string value)
        {
            var id = StylePropertyIds.Get(key);
            var index = IndexOf(id);

            if (index < 0)
            {
                value = null;
                return false;
            }

            value = _values[index];
            _count--;
            Array.Copy(_values, index + 1, _values, index, _count - index);
            _values[_count] = null!;
            _present[id >> 6] &= ~(1UL << id);
            return true;
        }

        public void Clear()
        {
            Array.Clear(_present);
            Array.Clear(_values, 0, _count);
            _count = 0;
        }

        /// <summary>Makes room for <paramref name="capacity"/> values.</summary>
        public int EnsureCapacity(int capacity)
        {
            if (_values.Length < capacity)
            {
                Array.Resize(ref _values, capacity);
            }

            return _values.Length;
        }

        public Enumerator GetEnumerator() => new(this);

        IEnumerator<KeyValuePair<string, string>> IEnumerable<KeyValuePair<string, string>>.GetEnumerator() => Entries().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => Entries().GetEnumerator();

        void ICollection<KeyValuePair<string, string>>.Add(KeyValuePair<string, string> item) => Add(item.Key, item.Value);

        bool ICollection<KeyValuePair<string, string>>.Contains(KeyValuePair<string, string> item) =>
            TryGetValue(item.Key, out var value) && value == item.Value;

        void ICollection<KeyValuePair<string, string>>.CopyTo(KeyValuePair<string, string>[] array, int arrayIndex)
        {
            foreach (var entry in this)
            {
                array[arrayIndex++] = entry;
            }
        }

        bool ICollection<KeyValuePair<string, string>>.Remove(KeyValuePair<string, string> item) =>
            TryGetValue(item.Key, out var value) && value == item.Value && Remove(item.Key);

        private IEnumerable<KeyValuePair<string, string>> Entries()
        {
            foreach (var entry in this)
            {
                yield return entry;
            }
        }

        /// <summary>The entries of <paramref name="source"/>, in place of the ones the map has.</summary>
        private void CopyEntriesFrom(StyleMap source)
        {
            _present = source._present.Length == 0 ? [] : (ulong[])source._present.Clone();
            _values = source._count == 0 ? [] : source._values[..source._count];
            _count = source._count;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int IndexOf(int id)
        {
            var word = id >> 6;
            var present = _present;

            if ((uint)word >= (uint)present.Length)
            {
                return -1;
            }

            var bits = present[word];
            var bit = 1UL << id;

            if ((bits & bit) == 0)
            {
                return -1;
            }

            var index = BitOperations.PopCount(bits & (bit - 1));

            for (var before = 0; before < word; before++)
            {
                index += BitOperations.PopCount(present[before]);
            }

            return index;
        }

        private void Set(int id, string value)
        {
            var word = id >> 6;
            var bit = 1UL << id;

            if (word < _present.Length && (_present[word] & bit) != 0)
            {
                _values[IndexOf(id)] = value;
                return;
            }

            if (word >= _present.Length)
            {
                Array.Resize(ref _present, Math.Max(word + 1, StylePropertyIds.Words));
            }

            _present[word] |= bit;
            var index = IndexOf(id);

            if (_count == _values.Length)
            {
                Array.Resize(ref _values, Math.Max(8, _count * 2));
            }

            Array.Copy(_values, index, _values, index + 1, _count - index);
            _values[index] = value;
            _count++;
        }

        /// <summary>Enumerates the entries in the order of the property numbers.</summary>
        public struct Enumerator : IEnumerator<KeyValuePair<string, string>>
        {
            private readonly StyleMap _map;
            private int _word;
            private ulong _bits;
            private int _index;
            private KeyValuePair<string, string> _current;

            internal Enumerator(StyleMap map)
            {
                _map = map;
                _word = -1;
                _bits = 0;
                _index = 0;
                _current = default;
            }

            public readonly KeyValuePair<string, string> Current => _current;

            readonly object IEnumerator.Current => _current;

            public bool MoveNext()
            {
                while (_bits == 0)
                {
                    if (++_word >= _map._present.Length)
                    {
                        return false;
                    }

                    _bits = _map._present[_word];
                }

                var id = (_word << 6) + BitOperations.TrailingZeroCount(_bits);
                _bits &= _bits - 1;
                _current = new KeyValuePair<string, string>(StylePropertyIds.Name(id), _map._values[_index++]);
                return true;
            }

            public void Reset()
            {
                _word = -1;
                _bits = 0;
                _index = 0;
            }

            public readonly void Dispose()
            {
            }
        }
    }

    /// <summary>
    /// The numbers of the properties of style maps (see <see cref="StyleMap"/>), handed out as
    /// names come up, the same number for any casing of a name. The names the renderer reads are
    /// literals, so a number is first looked up by the name's reference.
    /// </summary>
    internal static class StylePropertyIds
    {
        private const int CacheSize = 2048;

        private static readonly System.Threading.Lock s_lock = new();
        private static readonly Dictionary<string, int> s_byName = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Slot?[] s_cache = new Slot?[CacheSize];
        private static string[] s_names = [];

        /// <summary>The words of a map's bits that every number handed out so far fits in.</summary>
        public static int Words => (s_names.Length + 63) >> 6;

        public static string Name(int id) => s_names[id];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Get(string name)
        {
            var slot = s_cache[RuntimeHelpers.GetHashCode(name) & (CacheSize - 1)];
            return slot is not null && ReferenceEquals(slot.Name, name) ? slot.Id : GetSlow(name);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int GetSlow(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            int id;

            lock (s_lock)
            {
                if (!s_byName.TryGetValue(name, out id))
                {
                    id = s_names.Length;
                    s_byName[name] = id;
                    // a new array, so a reader of the old one never sees it grow
                    s_names = [.. s_names, name];
                }
            }

            // only a literal (interned) name comes again by the same reference: a name built on the
            // way would take the place of one that does
            if (ReferenceEquals(string.IsInterned(name), name))
            {
                s_cache[RuntimeHelpers.GetHashCode(name) & (CacheSize - 1)] = new Slot(name, id);
            }

            return id;
        }

        private sealed class Slot(string name, int id)
        {
            public string Name { get; } = name;

            public int Id { get; } = id;
        }
    }
}
