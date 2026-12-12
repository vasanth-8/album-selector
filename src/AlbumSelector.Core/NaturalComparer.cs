namespace AlbumSelector.Core;

public sealed class NaturalComparer : IComparer<string>
{
    public static NaturalComparer Instance { get; } = new();
    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                int a = i, b = j;
                while (i < x.Length && char.IsAsciiDigit(x[i])) i++;
                while (j < y.Length && char.IsAsciiDigit(y[j])) j++;
                var nx = x.AsSpan(a, i - a).TrimStart('0');
                var ny = y.AsSpan(b, j - b).TrimStart('0');
                int c = nx.Length.CompareTo(ny.Length);
                if (c == 0) c = nx.CompareTo(ny, StringComparison.Ordinal);
                if (c != 0) return c;
            }
            else
            {
                int c = char.ToUpperInvariant(x[i++]).CompareTo(char.ToUpperInvariant(y[j++]));
                if (c != 0) return c;
            }
        }
        return (x.Length - i).CompareTo(y.Length - j);
    }
}
