using System.Globalization;
using Tomlyn.Model;

namespace Flyway.net.Configuration;

/// <summary>
/// Typed access to a TOML table. Writing a value that reads the same as the one there leaves it
/// untouched, and writing null removes the key.
/// </summary>
internal sealed class TomlSection
{
    private readonly TomlTable _table;
    private readonly string _name;

    private TomlSection(TomlTable table, string name)
    {
        _table = table;
        _name = name;
    }

    public static TomlSection? Find(TomlTable parent, string key) =>
        parent.TryGetValue(key, out var value) ? new TomlSection(AsTable(value, key), key) : null;

    public static TomlSection GetOrAdd(TomlTable parent, string key)
    {
        if (!parent.TryGetValue(key, out var value))
        {
            parent[key] = value = new TomlTable();
        }

        return new TomlSection(AsTable(value, key), key);
    }

    public static void RemoveIfEmpty(TomlTable parent, string key)
    {
        if (parent.TryGetValue(key, out var value) && value is TomlTable { Count: 0 })
        {
            parent.Remove(key);
        }
    }

    public TomlSection Section(string key)
    {
        var section = GetOrAdd(_table, key);
        return new TomlSection(section._table, $"{_name}.{key}");
    }

    public IReadOnlyList<KeyValuePair<string, TomlSection>> Sections() => _table
        .Select(pair => new KeyValuePair<string, TomlSection>(
            pair.Key, new TomlSection(AsTable(pair.Value, $"{_name}.{pair.Key}"), $"{_name}.{pair.Key}")))
        .ToList();

    public void Remove(string key) => _table.Remove(key);

    public bool IsList(string key) => _table.TryGetValue(key, out var value) && value is TomlArray;

    public bool IsSection(string key) => _table.TryGetValue(key, out var value) && value is TomlTable or TomlTableArray;

    public string? String(string key) => _table.TryGetValue(key, out var value) ? Scalar(value, key) : null;

    public bool? Flag(string key)
    {
        var text = String(key);

        if (text is null)
        {
            return null;
        }

        return bool.TryParse(text, out var flag) ? flag : throw Wrong(key, "true or false");
    }

    public int? Number(string key)
    {
        var text = String(key);

        if (text is null)
        {
            return null;
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw Wrong(key, "a whole number");
    }

    /// <summary>An array, or the comma separated string Flyway also takes.</summary>
    public IReadOnlyList<string>? List(string key)
    {
        if (!_table.TryGetValue(key, out var value))
        {
            return null;
        }

        return value is TomlArray array
            ? array.Select(item => Scalar(item!, key)).ToList()
            : Scalar(value, key).Split(',').Select(item => item.Trim()).ToList();
    }

    public IReadOnlyDictionary<string, string>? Map(string key)
    {
        if (!_table.TryGetValue(key, out var value))
        {
            return null;
        }

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        Flatten(AsTable(value, key), string.Empty, map);
        return map;
    }

    // Unquoted dotted keys, such as a.b = "x", come as nested tables.
    private void Flatten(TomlTable table, string prefix, Dictionary<string, string> map)
    {
        foreach (var pair in table)
        {
            if (pair.Value is TomlTable nested)
            {
                Flatten(nested, $"{prefix}{pair.Key}.", map);
            }
            else
            {
                map[prefix + pair.Key] = Scalar(pair.Value, prefix + pair.Key);
            }
        }
    }

    // A list found there is replaced: AdditionalParameters can name any key.
    public void Set(string key, string? value) => Write(key, value, !IsList(key) && String(key) == value);

    public void Set(string key, bool? value) => Write(key, value, Flag(key) == value);

    public void Set(string key, int? value) => Write(key, value is null ? null : (object)(long)value.Value, Number(key) == value);

    public void Set(string key, IReadOnlyList<string>? values)
    {
        var current = List(key);
        var same = values is not null && current is not null && current.SequenceEqual(values);
        TomlArray? array = null;

        if (values is not null)
        {
            array = new TomlArray();

            foreach (var value in values)
            {
                array.Add(value);
            }
        }

        Write(key, array, same);
    }

    public void Set(string key, IReadOnlyDictionary<string, string>? values)
    {
        var current = Map(key);
        var same = values is not null && current is not null && current.Count == values.Count
            && values.All(pair => current.TryGetValue(pair.Key, out var value) && value == pair.Value);
        TomlTable? table = null;

        if (values is not null)
        {
            table = new TomlTable();

            foreach (var pair in values)
            {
                table[pair.Key] = pair.Value;
            }
        }

        Write(key, table, same);
    }

    private void Write(string key, object? value, bool same)
    {
        if (value is null)
        {
            _table.Remove(key);
        }
        else if (!same)
        {
            _table[key] = value;
        }
    }

    private string Scalar(object value, string key) => value switch
    {
        string text => text,
        bool flag => flag ? "true" : "false",
        TomlTable or TomlArray or TomlTableArray => throw Wrong(key, "a single value"),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static TomlTable AsTable(object value, string name) =>
        value as TomlTable ?? throw new FormatException($"'{name}' should be a table.");

    private FormatException Wrong(string key, string expected) => new($"'{_name}.{key}' should be {expected}.");
}
